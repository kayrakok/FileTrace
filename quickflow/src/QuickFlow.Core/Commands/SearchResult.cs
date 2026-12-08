namespace QuickFlow.Core.Commands;

public enum ResultCategory
{
    Calculation,
    Conversion,
    Currency,
    Text,
    Qr,
    Timer,
    Note,
    Clipboard,
    Application,
    Window,
    File,
    Folder,
    Command,
    Tool,
    Web,
    Info,
}

/// <summary>A secondary action shown for a result (Ctrl+Enter runs the first one).</summary>
public sealed record SecondaryAction(string Label, QfAction Action);

/// <summary>One row in the launcher.</summary>
public sealed class SearchResult
{
    public required string Title { get; init; }
    public string? Subtitle { get; init; }
    public required ResultCategory Category { get; init; }
    /// <summary>0..1000. Higher is better.</summary>
    public double Score { get; set; }
    public QfAction? Action { get; init; }
    public IReadOnlyList<SecondaryAction> SecondaryActions { get; init; } = [];
    /// <summary>Stable id used to learn what the user picks (frecency). Null = not tracked.</summary>
    public string? UsageKey { get; init; }
    /// <summary>Text placed on the clipboard by Ctrl+C on the row.</summary>
    public string? CopyText { get; init; }
    /// <summary>Optional PNG preview (QR codes).</summary>
    public byte[]? PreviewPng { get; init; }
    /// <summary>Text to put in the search box when the user presses Tab.</summary>
    public string? Completion { get; init; }
    /// <summary>A warning attached to the result, e.g. stale exchange rates.</summary>
    public string? Warning { get; init; }
    /// <summary>File path for file/app rows (used to load the shell icon).</summary>
    public string? IconPath { get; init; }

    public override string ToString() => $"{Category}: {Title} ({Score:0})";
}
