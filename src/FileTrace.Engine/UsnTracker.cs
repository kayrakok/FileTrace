using FileTrace.Core;
using FileTrace.Core.Logging;
using FileTrace.Core.Model;
using FileTrace.Core.Usn;
using FileTrace.Data;

namespace FileTrace.Engine;

/// <summary>
/// Tracks one NTFS volume through its USN change journal. Runs on a dedicated thread, reads the journal
/// incrementally (blocking while idle, so no polling), and commits events together with the cursor.
/// </summary>
public sealed class UsnTracker : VolumeTracker
{
    private Thread? _thread;
    private volatile bool _stop;
    private IUsnVolume? _vol;
    private readonly Lock _volLock = new();

    public const int MaxBatchChanges = 5000;
    public const int MaxBatchRecords = 50_000;
    public static readonly TimeSpan OpenSessionResumeWindow = TimeSpan.FromMinutes(10);

    public UsnTracker(TrackerContext ctx, VolumeRecord volume, VolumeInfo info) : base(ctx, volume, info) { }

    public override TrackingMode Mode => TrackingMode.UsnJournal;

    /// <summary>Signalled once the tracker has finished initialisation and is reading live records.</summary>
    public ManualResetEventSlim Ready { get; } = new(false);

    public override void Start()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = $"USN {Info.MountPoint}", Priority = ThreadPriority.BelowNormal };
        _thread.Start();
    }

    public override void Stop()
    {
        _stop = true;
        lock (_volLock) _vol?.CancelPendingRead();
        if (_thread is not null && _thread.IsAlive && Thread.CurrentThread != _thread) _thread.Join(TimeSpan.FromSeconds(15));
    }

    private void Run()
    {
        var log = Ctx.Log;
        try
        {
            using var vol = Ctx.Platform.OpenUsnVolume(Info);
            lock (_volLock) _vol = vol;
            RunWithVolume(vol);
            RaiseExited(TrackerExit.Stopped, null);
        }
        catch (UnauthorizedAccessException ex)
        {
            log.Warn($"{Info.MountPoint}: USN journal erişimi reddedildi (yönetici izni gerekli).");
            RaiseExited(TrackerExit.Unauthorized, ex);
        }
        catch (UsnNotSupportedException ex)
        {
            RaiseExited(TrackerExit.NotSupported, ex);
        }
        catch (VolumeGoneException ex)
        {
            log.Info($"{Info.MountPoint}: sürücü artık erişilebilir değil.");
            RaiseExited(TrackerExit.VolumeGone, ex);
        }
        catch (ReadCancelledException)
        {
            RaiseExited(TrackerExit.Stopped, null);
        }
        catch (Exception ex)
        {
            if (_stop) { RaiseExited(TrackerExit.Stopped, null); return; }
            log.Error($"{Info.MountPoint}: USN takibi hata ile durdu.", ex);
            RaiseExited(TrackerExit.Failed, ex);
        }
        finally
        {
            lock (_volLock) _vol = null;
        }
    }

    private void RunWithVolume(IUsnVolume vol)
    {
        var store = Ctx.Store;
        var settings = Ctx.Settings();
        var journal = vol.Query();
        if (journal is null)
        {
            if (!settings.CreateJournalIfMissing)
                throw new UsnNotSupportedException("journal_inactive");
            journal = vol.Create(32UL * 1024 * 1024, 8UL * 1024 * 1024);
            Ctx.Log.Info($"{Info.MountPoint}: USN journal oluşturuldu.");
        }

        var rec = store.GetVolume(Volume.Id)!;
        var continuity = JournalStateEvaluator.Evaluate(rec.JournalId, rec.ResumeUsn ?? rec.NextUsn, journal.Value);
        DirectoryMap map;
        long startUsn, suppressBefore;

        switch (continuity)
        {
            case JournalContinuity.Continue when rec.DirsReady:
                map = store.LoadDirectories(Volume.Id, vol.RootRef);
                startUsn = rec.ResumeUsn ?? rec.NextUsn!.Value;
                suppressBefore = rec.NextUsn!.Value;
                break;
            case JournalContinuity.FirstRun:
            {
                var import = settings.ImportJournalHistory;
                (map, startUsn) = Initialize(vol, import, Confidence.Medium);
                suppressBefore = startUsn;
                if (import) store.SetHistoryImported(Volume.Id);
                store.AddSystemEvent(Volume.Id, FileEventKind.TrackingStarted, Ctx.Clock(), "usn");
                break;
            }
            default:
            {
                // Journal reset / wraparound / invalid cursor: records are missing. Record a gap and recover what is left.
                var reason = continuity switch
                {
                    JournalContinuity.JournalReset => "journal_reset",
                    JournalContinuity.Wrapped => "journal_wrapped",
                    JournalContinuity.CursorInvalid => "cursor_invalid",
                    _ => "dirs_missing",
                };
                var gapStart = rec.LastEventTime ?? rec.LastSeen;
                var (newMap, next, oldest) = InitializeWithOldest(vol, importHistory: true, Confidence.Medium);
                map = newMap;
                startUsn = next;
                suppressBefore = next;
                var gapEnd = oldest ?? Ctx.Clock();
                if (continuity != JournalContinuity.Continue)
                {
                    store.AddGap(Volume.Id, gapStart, gapEnd < gapStart ? gapStart : gapEnd, reason);
                    Ctx.Log.Warn($"{Info.MountPoint}: takip boşluğu tespit edildi ({reason}).");
                }
                break;
            }
        }

        store.SetVolumeState(Volume.Id, connected: true, mode: TrackingMode.UsnJournal, status: VolumeStatus.Tracking, clearDetail: true);
        ReadLoop(vol, map, journal.Value.JournalId, startUsn, suppressBefore);
    }

    private (DirectoryMap Map, long NextUsn) Initialize(IUsnVolume vol, bool importHistory, Confidence confidence)
    {
        var (m, n, _) = InitializeWithOldest(vol, importHistory, confidence);
        return (m, n);
    }

    /// <summary>
    /// Builds the directory map from the MFT and optionally imports the history still present in the journal.
    /// Returns the map (state at the cursor), the cursor, and the timestamp of the oldest journal record.
    /// </summary>
    private (DirectoryMap Map, long NextUsn, DateTime? Oldest) InitializeWithOldest(IUsnVolume vol, bool importHistory, Confidence confidence)
    {
        var store = Ctx.Store;
        store.SetVolumeState(Volume.Id, status: VolumeStatus.Starting, detail: "indexing");
        var map = new DirectoryMap(vol.RootRef, 65536);
        foreach (var e in vol.EnumerateMft(directoriesOnly: true, CancellationToken.None))
        {
            if (_stop) throw new ReadCancelledException();
            map.Set(e.FileRef, e.ParentRef, e.Name, trackDirty: false);
        }
        var journal = vol.Query() ?? throw new JournalNotActiveException("journal disappeared");
        var end = journal.NextUsn;
        DateTime? oldest = null;

        if (importHistory && journal.FirstUsn < end)
        {
            store.SetVolumeState(Volume.Id, status: VolumeStatus.Starting, detail: "importing");
            // Pass 1: find the earliest record of every directory to rewind the map to the start of the window.
            var replay = new HistoryReplay();
            var usn = journal.FirstUsn;
            try
            {
                while (usn < end && !_stop)
                {
                    var res = vol.Read(usn, journal.JournalId, wait: false);
                    if (res.Records.Count == 0) break;
                    foreach (var r in res.Records)
                    {
                        if (r.Usn >= end) break;
                        oldest ??= r.TimeUtc;
                        replay.Observe(r);
                    }
                    usn = res.NextUsn;
                }
                replay.Rewind(map);

                // Pass 2: replay records forward and store the resulting history.
                var processor = new UsnChangeProcessor(Volume.Id, map, Info.MountPoint, Ctx.Settings().CreateFilter(), EventSource.HistoryImport, confidence);
                usn = journal.FirstUsn;
                var batch = new List<FileChange>();
                while (usn < end && !_stop)
                {
                    var res = vol.Read(usn, journal.JournalId, wait: false);
                    if (res.Records.Count == 0) break;
                    foreach (var r in res.Records)
                    {
                        if (r.Usn >= end) break;
                        processor.Process(r, batch);
                    }
                    usn = res.NextUsn;
                    if (batch.Count >= MaxBatchChanges)
                    {
                        store.ApplyBatch(Volume.Id, batch);
                        batch.Clear();
                    }
                }
                batch.AddRange(processor.FlushOpenSessions());
                if (batch.Count > 0) store.ApplyBatch(Volume.Id, batch);
                Ctx.Log.Info($"{Info.MountPoint}: journal geçmişi içe aktarıldı.");
            }
            catch (JournalEntryDeletedException)
            {
                // The journal wrapped while importing; continue with what we have.
                Ctx.Log.Warn($"{Info.MountPoint}: içe aktarma sırasında journal kayıtları silindi.");
            }
        }
        if (_stop) throw new ReadCancelledException();
        store.ReplaceDirectories(Volume.Id, map, new JournalCursor(journal.JournalId, end, end));
        store.SaveJournalInfo(Volume.Id, journal, oldest);
        return (map, end, oldest);
    }

    private void ReadLoop(IUsnVolume vol, DirectoryMap map, ulong journalId, long startUsn, long suppressBefore)
    {
        var store = Ctx.Store;
        var processor = new UsnChangeProcessor(Volume.Id, map, Info.MountPoint, Ctx.Settings().CreateFilter())
        {
            SuppressBeforeUsn = suppressBefore,
        };
        var settingsVersion = Ctx.Settings();
        var usn = startUsn;
        var committedUsn = Math.Max(startUsn, suppressBefore);
        var pending = new List<FileChange>();
        var records = 0;
        var caughtUp = false;
        var lastJournalInfo = DateTime.MinValue;
        Ready.Set();

        while (!_stop)
        {
            UsnReadResult res;
            try
            {
                res = vol.Read(usn, journalId, wait: caughtUp && pending.Count == 0);
                // USNs are byte offsets: the first record after our cursor must start exactly at it. If it does not,
                // records may have been purged while we waited; verify against the journal's lower bound.
                if (res.Records.Count > 0 && res.Records[0].Usn > usn)
                {
                    var check = vol.Query();
                    if (check is not null && Math.Max(check.Value.FirstUsn, check.Value.LowestValidUsn) > usn)
                        throw new JournalEntryDeletedException("records purged during read");
                }
            }
            catch (JournalEntryDeletedException)
            {
                // The journal wrapped while we were running (extreme activity). Restart initialisation.
                Commit(store, map, journalId, processor, pending, usn, ref committedUsn);
                var rec = store.GetVolume(Volume.Id)!;
                var (m, next, oldest) = InitializeWithOldest(vol, importHistory: true, Confidence.Medium);
                store.AddGap(Volume.Id, rec.LastEventTime ?? rec.LastSeen, oldest ?? Ctx.Clock(), "journal_wrapped");
                processor = new UsnChangeProcessor(Volume.Id, m, Info.MountPoint, Ctx.Settings().CreateFilter()) { SuppressBeforeUsn = next };
                map = m;
                usn = next;
                committedUsn = next;
                continue;
            }
            catch (JournalNotActiveException)
            {
                throw new UsnException("journal deleted");
            }
            catch (JournalDeleteInProgressException)
            {
                throw new UsnException("journal deleted");
            }

            if (!ReferenceEquals(settingsVersion, Ctx.Settings()))
            {
                settingsVersion = Ctx.Settings();
                processor.Filter = settingsVersion.CreateFilter();
            }

            if (res.Records.Count == 0)
            {
                usn = res.NextUsn;
                if (pending.Count > 0 || usn != committedUsn)
                    Commit(store, map, journalId, processor, pending, usn, ref committedUsn);
                caughtUp = true;
                records = 0;
                if (Ctx.Clock() - lastJournalInfo > TimeSpan.FromMinutes(10))
                {
                    lastJournalInfo = Ctx.Clock();
                    var info = vol.Query();
                    if (info is not null) store.SaveJournalInfo(Volume.Id, info.Value, null);
                    store.SetVolumeState(Volume.Id, lastSeen: Ctx.Clock());
                }
                continue;
            }

            foreach (var r in res.Records) processor.Process(r, pending);
            records += res.Records.Count;
            usn = res.NextUsn;

            if (pending.Count >= MaxBatchChanges || records >= MaxBatchRecords)
            {
                Commit(store, map, journalId, processor, pending, usn, ref committedUsn);
                records = 0;
            }
            else if (caughtUp)
            {
                // Live activity: wait a moment to collect related records into one transaction.
                Thread.Sleep(Ctx.BatchDelay);
            }
        }
        // Graceful stop: persist what we have. Open sessions stay recoverable through the resume cursor.
        Commit(store, map, journalId, processor, pending, usn, ref committedUsn);
    }

    private void Commit(TraceStore store, DirectoryMap map, ulong journalId, UsnChangeProcessor processor, List<FileChange> pending, long usn, ref long committedUsn)
    {
        var resume = processor.OldestOpenSessionUsn(Ctx.Clock() - OpenSessionResumeWindow) ?? usn;
        processor.DropSessionsOlderThan(Ctx.Clock() - TimeSpan.FromHours(6));
        var changes = Enrich(pending.ToList());
        store.ApplyBatch(Volume.Id, changes, map, new JournalCursor(journalId, usn, Math.Min(resume, usn)));
        pending.Clear();
        committedUsn = usn;
    }
}
