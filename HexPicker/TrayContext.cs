namespace HexPicker;

/// <summary>Owns the tray icon, global hotkey, eyedropper and windows for the app's lifetime.</summary>
internal sealed class TrayContext : ApplicationContext
{
    private const int RecentCount = 12;

    private readonly DataStore _store = new();
    private readonly HotkeyManager _hotkeys = new();
    private readonly NotifyIcon _tray;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _pickItem;
    private readonly ToolStripMenuItem _recentItem;
    private readonly ToolStripMenuItem _matchItem;
    private readonly Control _invoker = new();
    private readonly EventWaitHandle _showEvent;
    private readonly RegisteredWaitHandle _showWait;

    private MainForm? _main;
    private EyedropperForm? _picker;
    private SettingsForm? _settings;

    private AppSettings Settings => _store.Data.Settings;

    public TrayContext(bool startMinimized)
    {
        _ = _invoker.Handle; // create a window handle so background threads can marshal to the UI thread
        _store.Load();

        _hotkeys.Pressed += (_, _) => StartPick(fromMainWindow: false);

        _pickItem = new ToolStripMenuItem("Pick a color", null, (_, _) => StartPick(fromMainWindow: false))
        {
            Font = new Font(SystemFonts.MenuFont ?? Control.DefaultFont, FontStyle.Bold),
        };
        _recentItem = new ToolStripMenuItem("Recent colors");
        _matchItem = new ToolStripMenuItem("Match document colors");
        foreach (var (mode, label) in ColorUtil.MatchModes)
        {
            var m = mode;
            _matchItem.DropDownItems.Add(new ToolStripMenuItem(label, null, (_, _) => SetColorMatch(m)) { Tag = m });
        }
        _menu = new ContextMenuStrip();
        _menu.Items.Add(_pickItem);
        _menu.Items.Add(_recentItem);
        _menu.Items.Add(_matchItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Open HexPicker", null, (_, _) => ShowMain());
        _menu.Items.Add("Settings…", null, (_, _) => ShowSettings());
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Exit", null, (_, _) => Exit());

        _tray = new NotifyIcon
        {
            Icon = AppIcon.Tray,
            Text = "HexPicker",
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) ShowMain();
        };

        _store.Changed += (_, _) => { RefreshRecent(); RefreshMatchMenu(); };
        RefreshRecent();
        RefreshMatchMenu();
        ApplyHotkey(warnOnFailure: true);

        // Keep the startup entry pointing at this exe in case it was moved.
        if (Settings.RunOnStartup) StartupManager.Apply(true);

        // A second launch of the exe signals this event so we show the window instead.
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowEventName);
        _showWait = ThreadPool.RegisterWaitForSingleObject(_showEvent,
            (_, _) => _invoker.BeginInvoke(new Action(ShowMain)), null, Timeout.Infinite, false);

        if (_store.IsFirstRun)
        {
            try { _store.Save(); } catch { /* ignore */ }
            ShowMain();
            _tray.ShowBalloonTip(6000, "HexPicker is running",
                $"Press {Settings.Hotkey} anytime to pick a color. HexPicker lives here in the system tray.", ToolTipIcon.Info);
        }
        else if (!startMinimized)
        {
            ShowMain();
        }
    }

    // ---- Hotkey ---------------------------------------------------------------

    private void ApplyHotkey(bool warnOnFailure)
    {
        bool ok = _hotkeys.Register(Settings.Hotkey);
        _pickItem.ShortcutKeyDisplayString = ok ? Settings.Hotkey.ToString() : "(hotkey unavailable)";
        _tray.Text = Truncate($"HexPicker — {Settings.Hotkey} to pick a color", 63);
        if (!ok && warnOnFailure)
        {
            _tray.ShowBalloonTip(8000, "HexPicker hotkey unavailable",
                $"{Settings.Hotkey} is already used by another app. Right-click the tray icon > Settings to choose another.",
                ToolTipIcon.Warning);
        }
        _main?.RefreshHotkeyLabel();
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];

    // ---- Picking -----------------------------------------------------------------

    private void StartPick(bool fromMainWindow)
    {
        if (_picker != null) return;

        bool hideMain = fromMainWindow && _main is { Visible: true };
        if (!hideMain)
        {
            OpenPicker(restoreMain: false);
            return;
        }

        // Hide our own window first so it isn't in the way, give Windows a moment to repaint.
        _main!.Hide();
        var timer = new System.Windows.Forms.Timer { Interval = 250 };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            timer.Dispose();
            OpenPicker(restoreMain: true);
        };
        timer.Start();
    }

    private void OpenPicker(bool restoreMain)
    {
        if (_picker != null) return;
        try
        {
            _picker = new EyedropperForm(Settings.ColorMatch);
        }
        catch (Exception ex)
        {
            _picker = null;
            ReportError("Couldn't start the eyedropper", ex);
            if (restoreMain) ShowMain();
            return;
        }

        _picker.FormClosed += (_, _) =>
        {
            string? hex = _picker?.PickedHex;
            _picker = null;
            if (hex != null) OnPicked(hex);
            if (restoreMain || (hex != null && Settings.OpenWindowAfterPick)) ShowMain();
        };
        _picker.Show();
    }

    /// <summary>Shows an error dialog and appends details to %APPDATA%\HexPicker\error.log.</summary>
    private static void ReportError(string what, Exception ex)
    {
        string logPath = Path.Combine(DataStore.Folder, "error.log");
        try
        {
            Directory.CreateDirectory(DataStore.Folder);
            File.AppendAllText(logPath, $"[{DateTime.Now:u}] {what}{Environment.NewLine}{ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch { /* logging is best effort */ }
        MessageBox.Show($"{what}:\n\n{ex.Message}\n\nDetails were saved to:\n{logPath}",
            "HexPicker", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private void OnPicked(string hex)
    {
        _store.AddToHistory(hex);
        string text = ColorUtil.Format(hex, Settings);
        bool copied = ColorUtil.CopyToClipboard(text);
        if (Settings.ShowNotification)
        {
            _tray.ShowBalloonTip(2000,
                copied ? $"Copied {text}" : $"Picked {text}",
                copied ? $"RGB {ColorUtil.ToRgbString(hex)} — saved to history" : "Couldn't access the clipboard; the color is saved in history.",
                ToolTipIcon.None);
        }
    }

    // ---- Tray menu -----------------------------------------------------------------

    private void RefreshRecent()
    {
        foreach (ToolStripItem item in _recentItem.DropDownItems) item.Image?.Dispose();
        _recentItem.DropDownItems.Clear();

        var recent = _store.Data.History.Take(RecentCount).ToList();
        _recentItem.Enabled = recent.Count > 0;
        int size = SystemInformation.SmallIconSize.Height;
        foreach (var entry in recent)
        {
            string hex = entry.Hex;
            _recentItem.DropDownItems.Add(ColorUtil.Format(hex, Settings), ColorUtil.MakeSwatchImage(hex, size),
                (_, _) => ColorUtil.CopyToClipboard(ColorUtil.Format(hex, Settings)));
        }
    }

    private void SetColorMatch(ColorMatchMode mode)
    {
        var updated = SettingsForm.Clone(Settings);
        updated.ColorMatch = mode;
        _store.SaveSettings(updated);
    }

    private void RefreshMatchMenu()
    {
        foreach (ToolStripMenuItem item in _matchItem.DropDownItems)
            item.Checked = item.Tag is ColorMatchMode m && m == Settings.ColorMatch;
        _matchItem.Text = $"Match document colors: {ColorUtil.MatchModeShortName(Settings.ColorMatch)}";
    }

    // ---- Windows ----------------------------------------------------------------------

    private void ShowMain()
    {
        if (_main == null || _main.IsDisposed)
            _main = new MainForm(_store, () => StartPick(fromMainWindow: true), ShowSettings);

        _main.Show();
        if (_main.WindowState == FormWindowState.Minimized) _main.WindowState = FormWindowState.Normal;
        _main.Activate();
    }

    private void ShowSettings()
    {
        if (_settings != null)
        {
            _settings.Activate();
            return;
        }

        _settings = new SettingsForm(Settings,
            tryRegister: hk => _hotkeys.Register(hk),
            suspendHotkey: () => _hotkeys.Unregister(),
            resumeHotkey: () => _hotkeys.Register(Settings.Hotkey));

        _settings.FormClosed += (_, _) =>
        {
            var form = _settings;
            _settings = null;
            if (form?.DialogResult == DialogResult.OK)
            {
                bool startupChanged = form.Result.RunOnStartup != Settings.RunOnStartup;
                _store.SaveSettings(form.Result);
                if (startupChanged) StartupManager.Apply(Settings.RunOnStartup);
            }
            ApplyHotkey(warnOnFailure: false);
            form?.Dispose();
        };

        if (_main is { Visible: true }) _settings.Show(_main);
        else _settings.Show();
        _settings.Activate();
    }

    private void Exit()
    {
        _showWait.Unregister(null);
        _tray.Visible = false;
        _hotkeys.Dispose();
        _picker?.Close();
        _settings?.Close();
        if (_main != null)
        {
            _main.AllowClose = true;
            _main.Close();
        }
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tray.Dispose();
            _menu.Dispose();
            _showEvent.Dispose();
            _invoker.Dispose();
        }
        base.Dispose(disposing);
    }
}
