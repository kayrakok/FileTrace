namespace QuickFlow.Core.Currency;

public sealed record CurrencyStatus(RateFreshness Freshness, RateSnapshot? Snapshot, DateTimeOffset? LastAttempt, string? LastError);

/// <summary>
/// Keeps the latest rates in memory and in a local cache. Never presents cached rates as current: the
/// freshness is computed from the time of the last SUCCESSFUL fetch.
/// </summary>
public sealed class CurrencyService
{
    private readonly IReadOnlyList<IRateSource> _sources;
    private readonly IRateCache _cache;
    private readonly TimeProvider _time;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private RateSnapshot? _snapshot;
    private DateTimeOffset? _lastAttempt;
    private string? _lastError;
    private readonly object _loadLock = new();
    private volatile bool _loaded;

    public CurrencyService(IEnumerable<IRateSource> sources, IRateCache cache, TimeProvider? time = null)
    {
        _sources = sources.ToList();
        _cache = cache;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Rates older than this are shown as "last known" (default 12 hours; sources publish daily).</summary>
    public TimeSpan RefreshInterval { get; set; } = TimeSpan.FromHours(12);

    /// <summary>When false the service never touches the network (user setting).</summary>
    public bool OnlineEnabled { get; set; } = true;

    public event EventHandler? Updated;

    public CurrencyStatus Status
    {
        get
        {
            EnsureLoaded();
            var snap = _snapshot;
            if (snap is null) return new CurrencyStatus(RateFreshness.Unavailable, null, _lastAttempt, _lastError);
            var age = _time.GetUtcNow() - snap.FetchedAt;
            var fresh = age >= TimeSpan.Zero && age <= RefreshInterval ? RateFreshness.Current : RateFreshness.Stale;
            return new CurrencyStatus(fresh, snap, _lastAttempt, _lastError);
        }
    }

    private void EnsureLoaded()
    {
        if (_loaded) return;
        lock (_loadLock)
        {
            if (_loaded) return;
            try { _snapshot = _cache.Load(); } catch { _snapshot = null; }
            _loaded = true;
        }
    }

    public bool NeedsRefresh
    {
        get
        {
            var st = Status;
            if (!OnlineEnabled) return false;
            if (st.Freshness == RateFreshness.Current) return false;
            // Back off for 5 minutes after a failed attempt.
            return st.LastAttempt is null || _time.GetUtcNow() - st.LastAttempt > TimeSpan.FromMinutes(5);
        }
    }

    /// <summary>Fetches rates from the first source that works. Safe to call from any thread; never throws.</summary>
    public async Task<bool> RefreshAsync(bool force = false, CancellationToken cancellationToken = default)
    {
        if (!OnlineEnabled) return false;
        if (!force && !NeedsRefresh) return Status.Freshness == RateFreshness.Current;
        if (!await _refreshLock.WaitAsync(0, cancellationToken).ConfigureAwait(false)) return false;
        try
        {
            _lastAttempt = _time.GetUtcNow();
            var errors = new List<string>();
            foreach (var source in _sources)
            {
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    cts.CancelAfter(TimeSpan.FromSeconds(10));
                    var snap = await source.FetchAsync(cts.Token).ConfigureAwait(false);
                    if (!snap.Supports("TRY") || !snap.Supports("USD") || !snap.Supports("EUR"))
                        throw new InvalidDataException("Source is missing major currencies.");
                    _snapshot = snap;
                    _lastError = null;
                    _loaded = true;
                    try { _cache.Save(snap); } catch { /* cache is best effort */ }
                    Updated?.Invoke(this, EventArgs.Empty);
                    return true;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return false;
                }
                catch (Exception ex)
                {
                    // Keep only the exception type and the source name; no response bodies in logs.
                    errors.Add($"{source.Name}: {ex.GetType().Name}");
                }
            }
            _lastError = string.Join("; ", errors);
            Updated?.Invoke(this, EventArgs.Empty);
            return false;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public bool TryConvert(decimal amount, string from, string to, out decimal result, out CurrencyStatus status)
    {
        status = Status;
        result = 0;
        var snap = status.Snapshot;
        if (snap is null || !snap.Supports(from) || !snap.Supports(to)) return false;
        result = snap.Convert(amount, from, to);
        return true;
    }
}
