using System.Collections.ObjectModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using QuickFlow.App.Controls;
using QuickFlow.Core.Clipboard;
using QuickFlow.Core.Localization;

namespace QuickFlow.App.ViewModels;

public enum ClipFilter { All, Text, Link, Image, Pinned }

public sealed partial class ClipRow : ObservableObject
{
    public ClipRow(ClipItem item)
    {
        Item = item;
        Thumbnail = PngToImage.Load(item.ThumbnailPng);
    }

    public ClipItem Item { get; }
    public long Id => Item.Id;
    public string Glyph => Item.Kind switch { ClipKind.Link => Glyphs.Link, ClipKind.Image => Glyphs.Image, ClipKind.Files => Glyphs.Folder, _ => Glyphs.Text };
    public bool IsImage => Item.Kind == ClipKind.Image;
    public ImageSource? Thumbnail { get; }

    public string Preview => Item.Kind == ClipKind.Image
        ? L.F("clip.image", Item.ImageWidth, Item.ImageHeight)
        : Shorten(Item.Text);

    public string Meta
    {
        get
        {
            var when = Item.CreatedAt.ToLocalTime();
            var time = when.Date == DateTime.Today ? when.ToString("t", L.CultureFor(L.Current)) : when.ToString("g", L.CultureFor(L.Current));
            var kind = L.T("clip.kind." + Item.Kind.ToString().ToLowerInvariant());
            return string.IsNullOrEmpty(Item.SourceApp) ? $"{kind} · {time}" : $"{kind} · {Item.SourceApp} · {time}";
        }
    }

    [ObservableProperty]
    private bool _pinned;

    private static string Shorten(string text)
    {
        var t = text.Replace("\r\n", " ⏎ ").Replace('\n', ' ').Replace('\t', ' ').Trim();
        return t.Length > 400 ? t[..400] + "…" : t;
    }
}

public sealed partial class ClipboardViewModel : ObservableObject
{
    private readonly AppServices _services;
    private int _version;

    public ClipboardViewModel(AppServices services)
    {
        _services = services;
        Refresh();
    }

    public ObservableCollection<ClipRow> Items { get; } = [];

    [ObservableProperty]
    private string _search = "";

    [ObservableProperty]
    private ClipFilter _filter = ClipFilter.All;

    [ObservableProperty]
    private ClipRow? _selected;

    [ObservableProperty]
    private string _summary = "";

    public bool HistoryEnabled => _services.Settings.ClipboardHistoryEnabled;

    partial void OnSearchChanged(string value) => Refresh();
    partial void OnFilterChanged(ClipFilter value) => Refresh();

    public async void Refresh()
    {
        var version = ++_version;
        var search = Search;
        var filter = Filter;
        ClipKind? kind = filter switch { ClipFilter.Text => ClipKind.Text, ClipFilter.Link => ClipKind.Link, ClipFilter.Image => ClipKind.Image, _ => null };
        var pinned = filter == ClipFilter.Pinned;
        IReadOnlyList<ClipItem> items;
        int total;
        try
        {
            (items, total) = await Task.Run(() => (_services.Clipboard.Query(search, kind, pinned, 300), _services.Clipboard.Count()));
        }
        catch (Exception ex)
        {
            Infrastructure.Log.Error("Clipboard query", ex);
            return;
        }
        if (version != _version) return;
        var selectedId = Selected?.Id;
        Items.Clear();
        foreach (var i in items) Items.Add(new ClipRow(i) { Pinned = i.Pinned });
        Selected = Items.FirstOrDefault(r => r.Id == selectedId) ?? Items.FirstOrDefault();
        Summary = L.F("clipPage.summary", total);
        OnPropertyChanged(nameof(HistoryEnabled));
    }

    /// <summary>Puts the item back on the clipboard. Images are loaded in full only now.</summary>
    public bool Copy(ClipRow row)
    {
        var item = row.Item.Kind == ClipKind.Image ? _services.Clipboard.Get(row.Id) : row.Item;
        if (item is null) return false;
        if (item.Kind == ClipKind.Image)
        {
            if (item.ImagePng is null) return false;
            _services.SetClipboardImage(item.ImagePng);
        }
        else _services.SetClipboardText(item.Text);
        _services.Clipboard.MarkUsed(row.Id);
        return true;
    }

    public void TogglePin(ClipRow row)
    {
        row.Pinned = !row.Pinned;
        _services.Clipboard.SetPinned(row.Id, row.Pinned);
        if (Filter == ClipFilter.Pinned && !row.Pinned) Items.Remove(row);
    }

    public void Delete(ClipRow row)
    {
        _services.Clipboard.Delete(row.Id);
        var idx = Items.IndexOf(row);
        Items.Remove(row);
        if (Items.Count > 0) Selected = Items[Math.Min(idx, Items.Count - 1)];
        Summary = L.F("clipPage.summary", _services.Clipboard.Count());
    }

    public void DeleteAll(bool keepPinned)
    {
        _services.Clipboard.DeleteAll(keepPinned);
        Refresh();
    }
}
