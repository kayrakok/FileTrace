namespace QuickFlow.Core.Commands;

/// <summary>
/// Everything a search result can do. The app executes only these known action types (allowlist):
/// no result can ever ask the app to run a shell command line built from user input.
/// </summary>
public abstract record QfAction;

/// <summary>Copies text to the clipboard.</summary>
public sealed record CopyTextAction(string Text) : QfAction;

/// <summary>Copies a PNG image to the clipboard.</summary>
public sealed record CopyImageAction(byte[] Png) : QfAction;

/// <summary>Opens an existing file or folder with its default handler (shell "open" verb, no arguments).</summary>
public sealed record OpenPathAction(string Path) : QfAction;

/// <summary>Opens Explorer with the item selected.</summary>
public sealed record RevealInFolderAction(string Path) : QfAction;

/// <summary>Opens a URL. Only http, https and mailto schemes are allowed (see <see cref="UrlSafety"/>).</summary>
public sealed record OpenUrlAction(string Url) : QfAction;

/// <summary>Launches an indexed application (Start menu shortcut, executable or packaged app id).</summary>
public sealed record LaunchAppAction(string AppId, string Target, bool IsPackagedApp) : QfAction;

/// <summary>Brings an already open top-level window to the foreground.</summary>
public sealed record SwitchWindowAction(long Handle, string Title) : QfAction;

/// <summary>Opens one of QuickFlow's tool pages, optionally with input.</summary>
public sealed record OpenToolAction(ToolId Tool, string? Argument = null) : QfAction;

public sealed record StartTimerAction(TimeSpan Duration, string? Label) : QfAction;

public sealed record StartStopwatchAction : QfAction;

public sealed record CreateNoteAction(string Text) : QfAction;

/// <summary>Built-in system command from a fixed list. Destructive ones require confirmation.</summary>
public sealed record SystemCommandAction(SystemCommandId Command) : QfAction
{
    public bool RequiresConfirmation => SystemCommands.RequiresConfirmation(Command);
}

/// <summary>Re-copies a clipboard history item and optionally pastes it.</summary>
public sealed record ClipboardItemAction(long ItemId) : QfAction;

public enum ToolId
{
    Home,
    Clipboard,
    TextTools,
    QrStudio,
    Notes,
    Timer,
    Files,
    Converter,
    Calculator,
    Settings,
}

public enum SystemCommandId
{
    Lock,
    Sleep,
    Restart,
    Shutdown,
    SignOut,
    EmptyRecycleBin,
    OpenRecycleBin,
    TaskManager,
    WindowsSettings,
    ControlPanel,
    FileExplorer,
    QuickFlowSettings,
    QuickFlowQuit,
}

public static class SystemCommands
{
    public static bool RequiresConfirmation(SystemCommandId id) => id is SystemCommandId.Restart
        or SystemCommandId.Shutdown or SystemCommandId.SignOut or SystemCommandId.EmptyRecycleBin or SystemCommandId.Sleep;
}

public static class UrlSafety
{
    /// <summary>Returns a normalized absolute URL when <paramref name="text"/> is a safe web or mail link.</summary>
    public static bool TryGetSafeUrl(string? text, out string url)
    {
        url = "";
        if (string.IsNullOrWhiteSpace(text)) return false;
        var t = text.Trim();
        if (t.Any(char.IsWhiteSpace)) return false;
        if (t.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) t = "https://" + t;
        if (!Uri.TryCreate(t, UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeMailto) return false;
        if (uri.Scheme != Uri.UriSchemeMailto && string.IsNullOrEmpty(uri.Host)) return false;
        url = uri.AbsoluteUri;
        return true;
    }

    /// <summary>True for text that looks like a bare domain such as "example.com/path".</summary>
    public static bool LooksLikeDomain(string text)
    {
        var t = text.Trim();
        if (t.Length < 4 || t.Any(char.IsWhiteSpace) || t.Contains('@')) return false;
        var host = t.Split('/', 2)[0];
        var dot = host.LastIndexOf('.');
        if (dot <= 0 || dot >= host.Length - 2) return false;
        var tld = host[(dot + 1)..];
        return tld.All(char.IsAsciiLetter) && tld.Length is >= 2 and <= 12 && host.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-');
    }
}
