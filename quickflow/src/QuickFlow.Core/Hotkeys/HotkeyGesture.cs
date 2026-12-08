using System.Text;

namespace QuickFlow.Core.Hotkeys;

[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Win = 8,
}

/// <summary>A global hotkey such as "Alt+Space". <see cref="Key"/> uses Windows virtual-key names.</summary>
public sealed record HotkeyGesture(HotkeyModifiers Modifiers, string Key)
{
    public static readonly HotkeyGesture Default = new(HotkeyModifiers.Alt, "Space");

    /// <summary>Offered when the chosen hotkey is taken by another application.</summary>
    public static readonly HotkeyGesture[] Alternatives =
    [
        new(HotkeyModifiers.Control | HotkeyModifiers.Alt, "Space"),
        new(HotkeyModifiers.Alt | HotkeyModifiers.Shift, "Space"),
        new(HotkeyModifiers.Control | HotkeyModifiers.Shift, "Space"),
        new(HotkeyModifiers.Alt, "Q"),
        new(HotkeyModifiers.Control | HotkeyModifiers.Alt, "Q"),
        new(HotkeyModifiers.Win | HotkeyModifiers.Shift, "Space"),
    ];

    private static readonly Dictionary<string, int> NamedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Space"] = 0x20, ["Enter"] = 0x0D, ["Tab"] = 0x09, ["Escape"] = 0x1B, ["Esc"] = 0x1B, ["Backspace"] = 0x08,
        ["Insert"] = 0x2D, ["Delete"] = 0x2E, ["Home"] = 0x24, ["End"] = 0x23, ["PageUp"] = 0x21, ["PageDown"] = 0x22,
        ["Up"] = 0x26, ["Down"] = 0x28, ["Left"] = 0x25, ["Right"] = 0x27,
        ["OemPeriod"] = 0xBE, ["OemComma"] = 0xBC, ["OemMinus"] = 0xBD, ["OemPlus"] = 0xBB, ["Oem3"] = 0xC0, ["Oem5"] = 0xDC,
        ["Pause"] = 0x13, ["Scroll"] = 0x91, ["PrintScreen"] = 0x2C,
    };

    /// <summary>Windows virtual-key code, or 0 for unknown keys.</summary>
    public int VirtualKey
    {
        get
        {
            if (NamedKeys.TryGetValue(Key, out var vk)) return vk;
            if (Key.Length == 1)
            {
                var c = char.ToUpperInvariant(Key[0]);
                if (c is >= 'A' and <= 'Z' or >= '0' and <= '9') return c;
            }
            if (Key.Length is 2 or 3 && (Key[0] is 'F' or 'f') && int.TryParse(Key[1..], out var f) && f is >= 1 and <= 24) return 0x70 + f - 1;
            if (Key.StartsWith("D", StringComparison.Ordinal) && Key.Length == 2 && char.IsDigit(Key[1])) return Key[1];
            return 0;
        }
    }

    /// <summary>A hotkey needs at least one modifier unless it is a function key, and a known key.</summary>
    public bool IsValid
    {
        get
        {
            if (VirtualKey == 0) return false;
            var isFunctionKey = VirtualKey is >= 0x70 and <= 0x87;
            return Modifiers != HotkeyModifiers.None || isFunctionKey;
        }
    }

    public override string ToString()
    {
        var sb = new StringBuilder();
        if (Modifiers.HasFlag(HotkeyModifiers.Control)) sb.Append("Ctrl+");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) sb.Append("Alt+");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) sb.Append("Shift+");
        if (Modifiers.HasFlag(HotkeyModifiers.Win)) sb.Append("Win+");
        sb.Append(Key.Length == 2 && Key[0] == 'D' && char.IsDigit(Key[1]) ? Key[1..] : Key);
        return sb.ToString();
    }

    public static bool TryParse(string? text, out HotkeyGesture gesture)
    {
        gesture = Default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return false;
        var mods = HotkeyModifiers.None;
        foreach (var p in parts[..^1])
        {
            switch (p.ToLowerInvariant())
            {
                case "ctrl": case "control": mods |= HotkeyModifiers.Control; break;
                case "alt": mods |= HotkeyModifiers.Alt; break;
                case "shift": mods |= HotkeyModifiers.Shift; break;
                case "win": case "windows": case "meta": mods |= HotkeyModifiers.Win; break;
                default: return false;
            }
        }
        var key = parts[^1];
        if (key.Length == 1) key = key.ToUpperInvariant();
        var g = new HotkeyGesture(mods, key);
        if (!g.IsValid) return false;
        gesture = g;
        return true;
    }
}
