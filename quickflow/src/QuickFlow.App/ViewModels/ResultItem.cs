using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using QuickFlow.App.Controls;
using QuickFlow.Core.Commands;

namespace QuickFlow.App.ViewModels;

/// <summary>A launcher row ready for display.</summary>
public sealed partial class ResultItem : ObservableObject
{
    public ResultItem(SearchResult result, int index)
    {
        Result = result;
        Index = index;
        Glyph = Glyphs.For(result.Category);
        Preview = result.PreviewPng is null ? null : PngToImage.Load(result.PreviewPng);
    }

    public SearchResult Result { get; }
    public int Index { get; }
    public string Title => Result.Title;
    public string? Subtitle => Result.Subtitle;
    public string? Warning => Result.Warning;
    public string Glyph { get; }
    public ImageSource? Preview { get; }
    public bool HasSecondary => Result.SecondaryActions.Count > 0;
    public string? SecondaryLabel => Result.SecondaryActions.Count > 0 ? Result.SecondaryActions[0].Label : null;
    /// <summary>Alt+1..9 quick pick label.</summary>
    public string? QuickKey => Index < 9 ? $"Alt+{Index + 1}" : null;

    [ObservableProperty]
    private ImageSource? _icon;
}
