namespace HexPicker;

/// <summary>Text box that records a key combination instead of text.</summary>
internal sealed class HotkeyBox : TextBox
{
    private Hotkey _value = Hotkey.Default;

    public Hotkey Value
    {
        get => _value;
        set
        {
            _value = value;
            Text = value.ToString();
        }
    }

    public HotkeyBox()
    {
        ReadOnly = true;
        BackColor = SystemColors.Window;
        ShortcutsEnabled = false;
        Cursor = Cursors.Hand;
        TextAlign = HorizontalAlignment.Center;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var key = keyData & Keys.KeyCode;
        var mods = keyData & Keys.Modifiers;
        bool win = Native.IsWinKeyDown();

        // Let plain Tab / Shift+Tab move focus as usual.
        if (key == Keys.Tab && (mods == Keys.None || mods == Keys.Shift) && !win)
            return base.ProcessCmdKey(ref msg, keyData);

        if (Hotkey.IsModifierKey(key))
        {
            // Show the modifiers held so far.
            var partial = new Hotkey
            {
                Ctrl = (mods & Keys.Control) != 0,
                Alt = (mods & Keys.Alt) != 0,
                Shift = (mods & Keys.Shift) != 0,
                Win = win || key is Keys.LWin or Keys.RWin,
            };
            Text = partial + " + …";
            return true;
        }

        var candidate = new Hotkey
        {
            Ctrl = (mods & Keys.Control) != 0,
            Alt = (mods & Keys.Alt) != 0,
            Shift = (mods & Keys.Shift) != 0,
            Win = win,
            Key = key,
        };

        if (candidate.IsValid) Value = candidate;
        else Text = "Hold Ctrl / Alt / Shift / Win, then press a key";
        return true;
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        // Once everything is released, show the saved combo again (drops any partial "Ctrl + …").
        if (e.Modifiers == Keys.None && !Native.IsWinKeyDown()) Text = Value.ToString();
    }

    protected override void OnLeave(EventArgs e)
    {
        base.OnLeave(e);
        Text = Value.ToString();
    }
}
