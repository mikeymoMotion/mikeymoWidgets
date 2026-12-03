namespace HexPicker;

/// <summary>Registers one system-wide hotkey using a hidden message-only window.</summary>
internal sealed class HotkeyManager : NativeWindow, IDisposable
{
    private const int HotkeyId = 0x4850; // "HP"
    private static readonly IntPtr HWND_MESSAGE = new(-3);
    private bool _registered;

    public event EventHandler? Pressed;

    public HotkeyManager()
    {
        CreateHandle(new CreateParams { Parent = HWND_MESSAGE });
    }

    public bool Register(Hotkey hotkey)
    {
        Unregister();
        if (!hotkey.IsValid) return false;
        _registered = Native.RegisterHotKey(Handle, HotkeyId,
            hotkey.Modifiers | Native.MOD_NOREPEAT, (uint)(hotkey.Key & Keys.KeyCode));
        return _registered;
    }

    public void Unregister()
    {
        if (!_registered) return;
        Native.UnregisterHotKey(Handle, HotkeyId);
        _registered = false;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Native.WM_HOTKEY && m.WParam.ToInt32() == HotkeyId)
        {
            Pressed?.Invoke(this, EventArgs.Empty);
            return;
        }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        Unregister();
        DestroyHandle();
    }
}
