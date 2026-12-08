using System.Runtime.InteropServices;
using QuickFlow.Core.Hotkeys;

namespace QuickFlow.App.Infrastructure;

public enum HotkeyRegistration { Ok, InUse, Invalid, Failed }

/// <summary>Registers the global launcher hotkey with RegisterHotKey (no keyboard hook, no polling).</summary>
public sealed class HotkeyService : IDisposable
{
    private const int LauncherId = 0x5146; // "QF"
    private const int ProbeId = 0x5147;
    private readonly MessageWindow _window;
    private bool _registered;

    public HotkeyService(MessageWindow window)
    {
        _window = window;
        _window.Message += OnMessage;
    }

    public HotkeyGesture? Current { get; private set; }
    public event EventHandler? Pressed;

    private bool OnMessage(int msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == Native.WM_HOTKEY && wParam.ToInt32() == LauncherId)
        {
            Pressed?.Invoke(this, EventArgs.Empty);
            return true;
        }
        return false;
    }

    internal static uint ToModifiers(HotkeyGesture g)
    {
        uint m = Native.MOD_NOREPEAT;
        if (g.Modifiers.HasFlag(HotkeyModifiers.Alt)) m |= Native.MOD_ALT;
        if (g.Modifiers.HasFlag(HotkeyModifiers.Control)) m |= Native.MOD_CONTROL;
        if (g.Modifiers.HasFlag(HotkeyModifiers.Shift)) m |= Native.MOD_SHIFT;
        if (g.Modifiers.HasFlag(HotkeyModifiers.Win)) m |= Native.MOD_WIN;
        return m;
    }

    /// <summary>Replaces the current registration. On failure the previous hotkey stays active.</summary>
    public HotkeyRegistration Register(HotkeyGesture gesture)
    {
        if (!gesture.IsValid) return HotkeyRegistration.Invalid;
        if (_registered && Current == gesture) return HotkeyRegistration.Ok;
        var previous = Current;
        if (_registered) Native.UnregisterHotKey(_window.Handle, LauncherId);
        _registered = false;
        if (Native.RegisterHotKey(_window.Handle, LauncherId, ToModifiers(gesture), (uint)gesture.VirtualKey))
        {
            _registered = true;
            Current = gesture;
            Log.Info($"Hotkey registered: {gesture}");
            return HotkeyRegistration.Ok;
        }
        var err = Marshal.GetLastPInvokeError();
        Log.Warn($"Hotkey {gesture} failed: {err}");
        if (previous is not null && Native.RegisterHotKey(_window.Handle, LauncherId, ToModifiers(previous), (uint)previous.VirtualKey))
        {
            _registered = true;
            Current = previous;
        }
        else Current = null;
        return err == Native.ERROR_HOTKEY_ALREADY_REGISTERED ? HotkeyRegistration.InUse : HotkeyRegistration.Failed;
    }

    /// <summary>True when no other application holds the hotkey (registers and immediately releases it).</summary>
    public bool IsAvailable(HotkeyGesture gesture)
    {
        if (!gesture.IsValid) return false;
        if (gesture == Current && _registered) return true;
        if (!Native.RegisterHotKey(_window.Handle, ProbeId, ToModifiers(gesture), (uint)gesture.VirtualKey)) return false;
        Native.UnregisterHotKey(_window.Handle, ProbeId);
        return true;
    }

    public IReadOnlyList<HotkeyGesture> AvailableAlternatives() => HotkeyGesture.Alternatives.Where(IsAvailable).ToList();

    public void Unregister()
    {
        if (_registered) Native.UnregisterHotKey(_window.Handle, LauncherId);
        _registered = false;
        Current = null;
    }

    public void Dispose()
    {
        Unregister();
        _window.Message -= OnMessage;
    }
}
