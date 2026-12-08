using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QuickFlow.App.Controls;
using QuickFlow.App.Infrastructure;
using QuickFlow.Core.Commands;
using QuickFlow.Core.Localization;

namespace QuickFlow.App.ViewModels;

public sealed record FavoriteTool(ToolId Tool, string Label, string Glyph);

public sealed partial class LauncherViewModel : ObservableObject
{
    private readonly AppServices _services;
    private CancellationTokenSource? _cts;
    private int _version;

    public LauncherViewModel(AppServices services)
    {
        _services = services;
        _services.Currency.Updated += (_, _) => Application.Current?.Dispatcher.BeginInvoke(RefreshIfVisible);
        _services.SettingsChanged += (_, _) => { BuildFavorites(); OnPropertyChanged(nameof(HotkeyText)); };
        L.LanguageChanged += (_, _) => { BuildFavorites(); BuildExamples(); };
        BuildFavorites();
        BuildExamples();
    }

    public ObservableCollection<ResultItem> Results { get; } = [];
    public ObservableCollection<FavoriteTool> Favorites { get; } = [];
    public ObservableCollection<string> Examples { get; } = [];

    public bool IsVisible { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHome))]
    private string _query = "";

    [ObservableProperty]
    private int _selectedIndex = -1;

    [ObservableProperty]
    private ResultItem? _selected;

    [ObservableProperty]
    private string? _status;

    [ObservableProperty]
    private bool _hasRecent;

    public bool IsHome => Query.Trim().Length == 0;
    public string HotkeyText => _services.Hotkey?.Current?.ToString() ?? _services.Settings.Hotkey;

    partial void OnQueryChanged(string value) => Search(value);

    partial void OnSelectedIndexChanged(int value) => Selected = value >= 0 && value < Results.Count ? Results[value] : null;

    private void BuildFavorites()
    {
        Favorites.Clear();
        foreach (var t in _services.Settings.FavoriteTools.Take(8))
            Favorites.Add(new FavoriteTool(t, L.T("tool." + t), Glyphs.For(t)));
    }

    private void BuildExamples()
    {
        Examples.Clear();
        foreach (var e in L.Current == AppLanguage.Turkish
                     ? new[] { "250 / 5", "100 usd try", "10 km mil", "timer 15dk", "qr https://", "uuid", "kdv 1000", "not " }
                     : ["250 / 5", "100 usd try", "10 km mile", "timer 15m", "qr https://", "uuid", "vat 1000", "note "])
            Examples.Add(e);
    }

    public void RefreshIfVisible()
    {
        if (IsVisible) Search(Query);
    }

    public void Search(string q)
    {
        _cts?.Cancel();
        var cts = _cts = new CancellationTokenSource();
        var version = ++_version;
        Status = null;
        if (q.Trim().Length == 0)
        {
            ShowRecent();
            return;
        }
        var s = _services.Settings;
        var ctx = new QueryContext(AliasExpander.Expand(q, s.Aliases), s.LanguageEnum, DateTimeOffset.Now, cts.Token);
        var max = s.MaxResults;
        Task.Run(() => _services.Engine.Search(ctx, max), cts.Token).ContinueWith(t =>
        {
            if (t.IsCanceled || version != _version) return;
            if (t.IsFaulted)
            {
                Log.Error("Search failed", t.Exception);
                return;
            }
            Populate(t.Result);
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    private void Populate(IReadOnlyList<SearchResult> results)
    {
        Results.Clear();
        for (var i = 0; i < results.Count; i++) Results.Add(new ResultItem(results[i], i));
        SelectedIndex = Results.Count > 0 ? 0 : -1;
        LoadIcons();
    }

    private void ShowRecent()
    {
        var recent = new List<SearchResult>();
        try
        {
            foreach (var (key, title, detail, _) in _services.Usage.Recent(12))
            {
                var r = RecentResolver.Resolve(_services, key, title, detail);
                if (r is not null) recent.Add(r);
                if (recent.Count >= 5) break;
            }
        }
        catch (Exception ex) { Log.Error("Recent", ex); }
        HasRecent = recent.Count > 0;
        Populate(recent);
    }

    private void LoadIcons()
    {
        foreach (var item in Results.ToList())
        {
            var path = item.Result.IconPath;
            if (path is null) continue;
            _ = Task.Run(() => IconCache.Get(path)).ContinueWith(t =>
            {
                if (t.Status == TaskStatus.RanToCompletion && t.Result is not null) item.Icon = t.Result;
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }
    }

    public void Move(int delta)
    {
        if (Results.Count == 0) return;
        var i = SelectedIndex + delta;
        if (i < 0) i = delta < -1 ? 0 : Results.Count - 1;
        else if (i >= Results.Count) i = delta > 1 ? Results.Count - 1 : 0;
        SelectedIndex = i;
    }

    /// <summary>Runs the selected result. Returns true when the launcher should close.</summary>
    public bool Execute(int index, bool secondary, Window owner)
    {
        if (index < 0 || index >= Results.Count) return false;
        var r = Results[index].Result;
        var action = secondary && r.SecondaryActions.Count > 0 ? r.SecondaryActions[0].Action : r.Action;
        if (action is null)
        {
            // Hints have no action; Tab completion style: nothing to do.
            return false;
        }
        return Run(r, action, owner);
    }

    public bool Run(SearchResult r, QfAction action, Window owner)
    {
        var outcome = _services.Executor.Execute(action, owner);
        if (outcome is ExecutionResult.Done or ExecutionResult.Copied or ExecutionResult.OpenedTool)
        {
            if (r.UsageKey is { } key)
            {
                try { _services.Usage.Record(key, r.Title, r.Subtitle); } catch (Exception ex) { Log.Error("Usage", ex); }
            }
        }
        if (outcome == ExecutionResult.Copied)
        {
            Status = L.T("launcher.copied");
            return true;
        }
        return outcome is ExecutionResult.Done or ExecutionResult.OpenedTool;
    }

    public string? CopyTextOfSelected() => Selected?.Result.CopyText ?? Selected?.Result.Title;

    public void Complete()
    {
        if (Selected?.Result.Completion is { } c) Query = c;
    }

    [RelayCommand]
    private void OpenFavorite(FavoriteTool? f)
    {
        if (f is not null) _services.ShowStudio(f.Tool, null);
    }

    [RelayCommand]
    private void UseExample(string? e)
    {
        if (e is not null) Query = e;
    }
}

/// <summary>Turns a remembered usage key back into a runnable result for the "recent" list.</summary>
public static class RecentResolver
{
    public static SearchResult? Resolve(AppServices s, string key, string title, string? detail)
    {
        var colon = key.IndexOf(':');
        if (colon < 0) return null;
        var kind = key[..colon];
        var value = key[(colon + 1)..];
        switch (kind)
        {
            case "app":
                var app = s.Apps.Apps.FirstOrDefault(a => a.Id == value);
                if (app is null) return null;
                return new SearchResult
                {
                    Title = app.Name, Subtitle = L.T("launcher.recent"), Category = ResultCategory.Application,
                    Action = new LaunchAppAction(app.Id, app.Target, app.IsPackaged), UsageKey = key, IconPath = app.IconPath,
                };
            case "file":
                if (detail is null || (!File.Exists(detail) && !Directory.Exists(detail))) return null;
                return new SearchResult
                {
                    Title = title, Subtitle = detail, Category = Directory.Exists(detail) ? ResultCategory.Folder : ResultCategory.File,
                    Action = new OpenPathAction(detail), UsageKey = key, IconPath = detail, CopyText = detail,
                    SecondaryActions = [new SecondaryAction(L.T("action.reveal"), new RevealInFolderAction(detail))],
                };
            case "tool" when Enum.TryParse<ToolId>(value, out var tool):
                return new SearchResult { Title = L.T("tool." + tool), Subtitle = L.T("tool." + tool + ".desc"), Category = ResultCategory.Tool, Action = new OpenToolAction(tool), UsageKey = key };
            case "sys" when Enum.TryParse<SystemCommandId>(value, out var cmd):
                return new SearchResult { Title = L.T("sys." + cmd), Subtitle = L.T("sys.command"), Category = ResultCategory.Command, Action = new SystemCommandAction(cmd), UsageKey = key };
            case "custom":
                var c = s.Settings.CustomCommands.FirstOrDefault(x => x.Keyword.Equals(value, StringComparison.OrdinalIgnoreCase));
                if (c is null) return null;
                QfAction a = c.Target.Contains("://") && UrlSafety.TryGetSafeUrl(c.Target.Replace("{query}", ""), out var u) ? new OpenUrlAction(u) : new OpenPathAction(c.Target);
                return new SearchResult { Title = string.IsNullOrWhiteSpace(c.Title) ? c.Keyword : c.Title, Subtitle = c.Target, Category = ResultCategory.Command, Action = a, UsageKey = key };
        }
        return null;
    }
}
