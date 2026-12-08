using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using QuickFlow.App.Infrastructure;
using QuickFlow.Core.Commands;
using QuickFlow.Core.Files;
using QuickFlow.Core.Localization;
using QuickFlow.Core.Text;

namespace QuickFlow.App.Views.Pages;

public partial class FilesPage : UserControl, IPage, IDisposable
{
    private readonly AppServices _services;
    private readonly DispatcherTimer _planTimer;
    private readonly List<string> _renameFiles = [];
    private IReadOnlyList<RenamePlanItem> _plan = [];
    private IReadOnlyList<RenameOutcome>? _lastOutcome;
    private FileDetails? _details;
    private CancellationTokenSource? _hashCts;
    private List<KeyValuePair<string, string>> _hashes = [];

    public sealed record PlanRow(string Source, string OldName, string NewName, string StatusText, bool IsOk, bool IsProblem);

    public FilesPage(AppServices services)
    {
        _services = services;
        InitializeComponent();
        _planTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(200), DispatcherPriority.Background, (_, _) => { _planTimer!.Stop(); BuildPlan(); }, Dispatcher);
        _planTimer.Stop();
        CaseBox.ItemsSource = new[]
        {
            (L.T("filesPage.caseKeep"), (CaseMode?)null), (L.T("text.case.lower"), CaseMode.Lower), (L.T("text.case.upper"), CaseMode.Upper),
            (L.T("text.case.title"), CaseMode.Title), ("kebab-case", CaseMode.Kebab), ("snake_case", CaseMode.Snake),
        }.Select(x => new ComboBoxItem { Content = x.Item1, Tag = x.Item2 }).ToList();
        CaseBox.SelectedIndex = 0;
    }

    /// <summary>Argument: a path ("info") or "rename".</summary>
    public void OnNavigated(string? argument)
    {
        if (argument == "rename") { TabRename.IsChecked = true; return; }
        if (!string.IsNullOrWhiteSpace(argument) && PathSafety.TryNormalizeUserPath(argument) is { } full && (File.Exists(full) || Directory.Exists(full)))
        {
            TabInfo.IsChecked = true;
            ShowDetails(full);
        }
    }

    private void OnTab(object sender, RoutedEventArgs e)
    {
        if (InfoPanel is null) return;
        var rename = TabRename.IsChecked == true;
        InfoPanel.Visibility = rename ? Visibility.Collapsed : Visibility.Visible;
        RenamePanel.Visibility = rename ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0) return;
        if (TabRename.IsChecked == true) AddRenameFiles(paths);
        else ShowDetails(paths[0]);
    }

    // ---------- Info & hash ----------

    private void OnChooseFile(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { CheckFileExists = true };
        if (dlg.ShowDialog(Window.GetWindow(this)) == true) ShowDetails(dlg.FileName);
    }

    private void OnChooseFolder(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog();
        if (dlg.ShowDialog(Window.GetWindow(this)) == true) ShowDetails(dlg.FolderName);
    }

    private void ShowDetails(string path)
    {
        _hashCts?.Cancel();
        try
        {
            _details = FileDetailsReader.Read(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            _details = null;
            DetailsCard.Visibility = HashCard.Visibility = Visibility.Collapsed;
            ConfirmDialog.Info(Window.GetWindow(this), L.T("tool.Files"), L.T(ex is UnauthorizedAccessException ? "file.error.access" : "rename.error.missing"));
            return;
        }
        var d = _details;
        var c = L.CultureFor(L.Current);
        var tr = L.Current == AppLanguage.Turkish;
        FileIcon.Source = IconCache.Get(d.FullPath);
        FileName.Text = d.Name;
        FileType.Text = d.IsDirectory ? L.T("filesPage.folder") : IconCache.TypeName(d.FullPath) ?? ExtensionInfo.Describe(d.Extension, tr) ?? d.Extension.TrimStart('.').ToUpperInvariant();
        var props = new List<KeyValuePair<string, string>>
        {
            new(L.T("filesPage.location"), Path.GetDirectoryName(d.FullPath) ?? d.FullPath),
        };
        if (d.SizeBytes is { } size) props.Add(new(L.T("filesPage.size"), FileDetailsReader.FormatSize(size, c, L.T("filesPage.bytes"))));
        if (d.ItemCount is { } count) props.Add(new(L.T("filesPage.items"), count > 100_000 ? "100.000+" : count.ToString("N0", c)));
        if (!d.IsDirectory && ExtensionInfo.Describe(d.Extension, tr) is { } desc) props.Add(new(L.T("filesPage.kind"), desc));
        props.Add(new(L.T("filesPage.created"), d.Created.ToString("F", c)));
        props.Add(new(L.T("filesPage.modified"), d.Modified.ToString("F", c)));
        props.Add(new(L.T("filesPage.accessed"), d.Accessed.ToString("F", c)));
        props.Add(new(L.T("filesPage.attributes"), DescribeAttributes(d.Attributes)));
        Props.ItemsSource = props;
        DetailsCard.Visibility = Visibility.Visible;
        HashCard.Visibility = d.IsDirectory ? Visibility.Collapsed : Visibility.Visible;
        _hashes = [];
        HashList.ItemsSource = null;
        HashProgress.Visibility = Visibility.Collapsed;
        VerifyResult.Text = "";
    }

    private static string DescribeAttributes(FileAttributes a)
    {
        var parts = new List<string>();
        if (a.HasFlag(FileAttributes.ReadOnly)) parts.Add(L.T("filesPage.attrReadOnly"));
        if (a.HasFlag(FileAttributes.Hidden)) parts.Add(L.T("filesPage.attrHidden"));
        if (a.HasFlag(FileAttributes.System)) parts.Add(L.T("filesPage.attrSystem"));
        if (a.HasFlag(FileAttributes.Archive)) parts.Add(L.T("filesPage.attrArchive"));
        if (a.HasFlag(FileAttributes.Compressed)) parts.Add(L.T("filesPage.attrCompressed"));
        if (a.HasFlag(FileAttributes.Encrypted)) parts.Add(L.T("filesPage.attrEncrypted"));
        if (a.HasFlag(FileAttributes.ReparsePoint)) parts.Add(L.T("filesPage.attrLink"));
        return parts.Count == 0 ? "—" : string.Join(", ", parts);
    }

    private async void OnHash(object sender, RoutedEventArgs e)
    {
        if (_details is null || _details.IsDirectory) return;
        _hashCts?.Cancel();
        var cts = _hashCts = new CancellationTokenSource();
        var path = _details.FullPath;
        HashButton.IsEnabled = false;
        CancelHash.Visibility = Visibility.Visible;
        HashProgress.Visibility = Visibility.Visible;
        HashProgress.Value = 0;
        var results = new List<KeyValuePair<string, string>>();
        var kinds = new[] { HashAlgorithmKind.Md5, HashAlgorithmKind.Sha1, HashAlgorithmKind.Sha256, HashAlgorithmKind.Sha512 };
        try
        {
            for (var i = 0; i < kinds.Length; i++)
            {
                var k = kinds[i];
                var step = i;
                var progress = new Progress<double>(p => HashProgress.Value = (step + p) / kinds.Length);
                var hash = await Task.Run(async () =>
                {
                    await using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, FileOptions.Asynchronous | FileOptions.SequentialScan);
                    return await TextTools.HashStreamAsync(fs, k, progress, cts.Token);
                }, cts.Token);
                results.Add(new(k.ToString().ToUpperInvariant().Replace("SHA", "SHA-"), hash));
                HashList.ItemsSource = results.ToList();
            }
            _hashes = results;
            CheckExpected();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            VerifyResult.Text = L.T("file.error.access");
            VerifyResult.Foreground = (System.Windows.Media.Brush)FindResource("Danger");
        }
        finally
        {
            if (ReferenceEquals(_hashCts, cts))
            {
                HashButton.IsEnabled = true;
                CancelHash.Visibility = Visibility.Collapsed;
                HashProgress.Visibility = Visibility.Collapsed;
            }
        }
    }

    private void OnCancelHash(object sender, RoutedEventArgs e) => _hashCts?.Cancel();

    private void OnCopyHash(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is KeyValuePair<string, string> kv) _services.SetClipboardText(kv.Value);
    }

    private void OnExpectedHash(object sender, TextChangedEventArgs e) => CheckExpected();

    private void CheckExpected()
    {
        var expected = new string(ExpectedHash.Text.Where(char.IsAsciiHexDigit).ToArray());
        if (expected.Length == 0) { VerifyResult.Text = ""; return; }
        if (_hashes.Count == 0) { VerifyResult.Text = L.T("filesPage.verifyFirst"); VerifyResult.Foreground = (System.Windows.Media.Brush)FindResource("TextTertiary"); return; }
        var match = _hashes.FirstOrDefault(h => h.Value.Equals(expected, StringComparison.OrdinalIgnoreCase));
        var ok = match.Key is not null;
        VerifyResult.Text = ok ? L.F("filesPage.verifyOk", match.Key) : L.T("filesPage.verifyFail");
        VerifyResult.Foreground = (System.Windows.Media.Brush)FindResource(ok ? "Success" : "Danger");
    }

    private void OnCopyPath(object sender, RoutedEventArgs e) { if (_details is not null) _services.SetClipboardText(_details.FullPath); }
    private void OnReveal(object sender, RoutedEventArgs e) { if (_details is not null) _services.Executor.Execute(new RevealInFolderAction(_details.FullPath), Window.GetWindow(this)); }
    private void OnOpen(object sender, RoutedEventArgs e) { if (_details is not null) _services.Executor.Execute(new OpenPathAction(_details.FullPath), Window.GetWindow(this)); }

    // ---------- Batch rename ----------

    private void OnAddFiles(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Multiselect = true, CheckFileExists = true };
        if (dlg.ShowDialog(Window.GetWindow(this)) == true) AddRenameFiles(dlg.FileNames);
    }

    private void AddRenameFiles(IEnumerable<string> paths)
    {
        foreach (var p in paths)
        {
            if (PathSafety.TryNormalizeUserPath(p) is not { } full) continue;
            if (!File.Exists(full) && !Directory.Exists(full)) continue;
            if (_renameFiles.Contains(full, StringComparer.OrdinalIgnoreCase)) continue;
            if (_renameFiles.Count >= 5000) break;
            _renameFiles.Add(full);
        }
        _lastOutcome = null;
        UndoButton.IsEnabled = false;
        BuildPlan();
    }

    private void OnClearList(object sender, RoutedEventArgs e)
    {
        _renameFiles.Clear();
        _lastOutcome = null;
        UndoButton.IsEnabled = false;
        BuildPlan();
    }

    private void OnRuleChanged(object sender, RoutedEventArgs e)
    {
        if (_planTimer is null) return;
        _planTimer.Stop();
        _planTimer.Start();
    }

    private RenameRules Rules() => new()
    {
        Find = FindBox.Text,
        Replace = ReplaceBox.Text,
        MatchCase = MatchCase.IsChecked == true,
        UseRegex = UseRegex.IsChecked == true,
        Prefix = PrefixBox.Text,
        Suffix = SuffixBox.Text,
        UseTemplate = UseTemplate.IsChecked == true,
        Template = TemplateBox.Text,
        NumberStart = int.TryParse(NumStart.Text, out var s) ? Math.Clamp(s, 0, 1_000_000) : 1,
        NumberPadding = int.TryParse(NumPad.Text, out var p) ? Math.Clamp(p, 0, 10) : 2,
        Case = (CaseBox.SelectedItem as ComboBoxItem)?.Tag as CaseMode?,
        NewExtension = string.IsNullOrWhiteSpace(ExtBox.Text) ? null : ExtBox.Text.Trim(),
    };

    private void BuildPlan()
    {
        if (PlanList is null) return;
        _plan = _renameFiles.Count == 0 ? [] : BatchRename.Plan(_renameFiles, Rules());
        PlanList.ItemsSource = _plan.Select(i => new PlanRow(i.SourcePath, i.OldName, i.NewName, StatusText(i), i.Status == RenameStatus.Ok,
            i.Status is RenameStatus.Conflict or RenameStatus.Invalid or RenameStatus.Missing)).ToList();
        PlanEmpty.Visibility = _plan.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var ok = _plan.Count(i => i.Status == RenameStatus.Ok);
        var bad = _plan.Count(i => i.Status is RenameStatus.Conflict or RenameStatus.Invalid or RenameStatus.Missing);
        ApplyButton.IsEnabled = ok > 0;
        RenameInfo.Text = _plan.Count == 0 ? "" : L.F("filesPage.planSummary", _plan.Count, ok, bad);
    }

    private static string StatusText(RenamePlanItem i) => i.Status switch
    {
        RenameStatus.Ok => "✓",
        RenameStatus.Unchanged => L.T("filesPage.unchanged"),
        _ => L.T(i.ErrorKey ?? "rename.error.io"),
    };

    private void OnApply(object sender, RoutedEventArgs e)
    {
        var ok = _plan.Where(i => i.Status == RenameStatus.Ok).ToList();
        if (ok.Count == 0) return;
        if (!ConfirmDialog.Ask(Window.GetWindow(this), L.T("filesPage.confirmTitle"), L.F("filesPage.confirmBody", ok.Count), L.T("filesPage.apply"))) return;
        var outcome = BatchRename.Apply(_plan);
        _lastOutcome = outcome;
        var success = outcome.Count(o => o.Success);
        var failed = outcome.Count - success;
        // Track the new names so further rules apply to the renamed files.
        foreach (var o in outcome.Where(o => o.Success && o.TargetPath is not null))
        {
            var idx = _renameFiles.FindIndex(p => p.Equals(o.SourcePath, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0) _renameFiles[idx] = o.TargetPath!;
        }
        UndoButton.IsEnabled = success > 0;
        BuildPlan();
        RenameInfo.Text = L.F("filesPage.applied", success, failed);
        Log.Info($"Batch rename: {success} renamed, {failed} failed");
    }

    private void OnUndo(object sender, RoutedEventArgs e)
    {
        if (_lastOutcome is null) return;
        var undone = BatchRename.Undo(_lastOutcome);
        foreach (var o in undone.Where(o => o.Success && o.TargetPath is not null))
        {
            var idx = _renameFiles.FindIndex(p => p.Equals(o.SourcePath, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0) _renameFiles[idx] = o.TargetPath!;
        }
        _lastOutcome = null;
        UndoButton.IsEnabled = false;
        BuildPlan();
        RenameInfo.Text = L.F("filesPage.undone", undone.Count(o => o.Success), undone.Count(o => !o.Success));
    }

    public void Dispose() => _hashCts?.Cancel();
}
