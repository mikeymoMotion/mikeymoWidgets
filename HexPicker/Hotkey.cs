namespace HexPicker;

/// <summary>A global hotkey combination, e.g. Ctrl + Alt + H.</summary>
public sealed class Hotkey
{
    public bool Ctrl { get; set; }
    public bool Alt { get; set; }
    public bool Shift { get; set; }
    public bool Win { get; set; }
    public Keys Key { get; set; }

    public static Hotkey Default => new() { Ctrl = true, Alt = true, Key = Keys.H };

    public uint Modifiers =>
        (Ctrl ? Native.MOD_CONTROL : 0) |
        (Alt ? Native.MOD_ALT : 0) |
        (Shift ? Native.MOD_SHIFT : 0) |
        (Win ? Native.MOD_WIN : 0);

    public bool HasModifier => Ctrl || Alt || Shift || Win;

    public bool IsValid
    {
        get
        {
            var key = Key & Keys.KeyCode;
            if (key == Keys.None || IsModifierKey(key)) return false;
            // Function keys may be used on their own; everything else needs a modifier.
            return HasModifier || (key >= Keys.F1 && key <= Keys.F24);
        }
    }

    public static bool IsModifierKey(Keys key) => key is
        Keys.ControlKey or Keys.LControlKey or Keys.RControlKey or
        Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey or
        Keys.Menu or Keys.LMenu or Keys.RMenu or
        Keys.LWin or Keys.RWin;

    public override string ToString()
    {
        var parts = new List<string>();
        if (Ctrl) parts.Add("Ctrl");
        if (Alt) parts.Add("Alt");
        if (Shift) parts.Add("Shift");
        if (Win) parts.Add("Win");
        var key = Key & Keys.KeyCode;
        if (key != Keys.None) parts.Add(KeyName(key));
        return parts.Count == 0 ? "(none)" : string.Join(" + ", parts);
    }

    public static string KeyName(Keys key)
    {
        if (key >= Keys.D0 && key <= Keys.D9) return ((char)('0' + (key - Keys.D0))).ToString();
        if (key >= Keys.NumPad0 && key <= Keys.NumPad9) return "Num " + (key - Keys.NumPad0);
        return key switch
        {
            Keys.OemQuestion => "/",
            Keys.OemPeriod => ".",
            Keys.Oemcomma => ",",
            Keys.OemSemicolon => ";",
            Keys.OemQuotes => "'",
            Keys.OemOpenBrackets => "[",
            Keys.OemCloseBrackets => "]",
            Keys.OemPipe => "\\",
            Keys.OemMinus => "-",
            Keys.Oemplus => "=",
            Keys.Oemtilde => "`",
            Keys.Next => "PageDown",
            Keys.Prior => "PageUp",
            Keys.Return => "Enter",
            Keys.Capital => "CapsLock",
            _ => key.ToString(),
        };
    }
}
