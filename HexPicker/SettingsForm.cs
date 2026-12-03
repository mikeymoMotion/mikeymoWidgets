using System.Diagnostics;
using System.Text.Json;

namespace HexPicker;

internal sealed class SettingsForm : Form
{
    private readonly Func<Hotkey, bool> _tryRegister;
    private readonly HotkeyBox _hotkey;
    private readonly CheckBox _runOnStartup;
    private readonly CheckBox _includeHash;
    private readonly CheckBox _lowercase;
    private readonly CheckBox _notify;
    private readonly CheckBox _openAfterPick;
    private readonly NumericUpDown _maxHistory;
    private readonly ComboBox _colorMatch;
    private readonly DataGridView _rules;

    /// <summary>The edited settings (valid when the dialog returns OK).</summary>
    public AppSettings Result { get; private set; }

    /// <param name="current">Current settings (not modified).</param>
    /// <param name="tryRegister">Registers a hotkey globally; returns false if Windows refused it.</param>
    /// <param name="suspendHotkey">Called while the hotkey box has focus so the old hotkey doesn't fire.</param>
    /// <param name="resumeHotkey">Re-registers the saved hotkey.</param>
    public SettingsForm(AppSettings current, Func<Hotkey, bool> tryRegister, Action suspendHotkey, Action resumeHotkey)
    {
        _tryRegister = tryRegister;
        Result = Clone(current);

        Text = "HexPicker Settings";
        Icon = AppIcon.Window;
        Font = new Font("Segoe UI", 9f);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(14);

        var layout = new TableLayoutPanel
        {
            ColumnCount = 2,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        // Hotkey
        layout.Controls.Add(new Label { Text = "Eyedropper hotkey:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 10, 0) }, 0, 0);
        _hotkey = new HotkeyBox { Value = current.Hotkey, Width = 220 };
        _hotkey.Enter += (_, _) => suspendHotkey();
        _hotkey.Leave += (_, _) => resumeHotkey();
        layout.Controls.Add(_hotkey, 1, 0);
        layout.Controls.Add(new Label
        {
            Text = "Click the box, then press the new key combination.",
            AutoSize = true,
            ForeColor = Color.Gray,
            Margin = new Padding(3, 0, 3, 12),
        }, 1, 1);

        _runOnStartup = AddCheck(layout, "Run HexPicker when Windows starts", current.RunOnStartup);
        _includeHash = AddCheck(layout, "Include \"#\" when copying hex codes", current.IncludeHash);
        _lowercase = AddCheck(layout, "Copy hex codes in lowercase", current.Lowercase);
        _notify = AddCheck(layout, "Show a notification after picking a color", current.ShowNotification);
        _openAfterPick = AddCheck(layout, "Open the HexPicker window after picking", current.OpenWindowAfterPick);

        int row = _nextRow;
        layout.Controls.Add(new Label { Text = "Match document colors:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 14, 10, 0) }, 0, row);
        _colorMatch = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300, Margin = new Padding(3, 10, 3, 3) };
        foreach (var (_, label) in ColorUtil.MatchModes) _colorMatch.Items.Add(label);
        _colorMatch.SelectedIndex = Math.Max(0, Array.FindIndex(ColorUtil.MatchModes, m => m.Mode == current.ColorMatch));
        layout.Controls.Add(_colorMatch, 1, row);
        layout.Controls.Add(new Label
        {
            Text = "Design apps shift colors when drawing them on screen. HexPicker converts the\n" +
                   "screen value back to your document's value using the color space below.",
            AutoSize = true,
            ForeColor = Color.Gray,
            Margin = new Padding(3, 0, 3, 4),
        }, 1, row + 1);
        row += 2;

        // Per-app rules used by Automatic mode.
        layout.Controls.Add(new Label { Text = "Per-app color spaces:", AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Top, Margin = new Padding(0, 8, 10, 0) }, 0, row);
        _rules = new DataGridView
        {
            Width = 380,
            Height = 130,
            AllowUserToAddRows = true,
            AllowUserToDeleteRows = true,
            AllowUserToResizeRows = false,
            RowHeadersWidth = 24,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = SystemColors.Window,
            EditMode = DataGridViewEditMode.EditOnEnter,
            Margin = new Padding(3, 6, 3, 3),
        };
        var appColumn = new DataGridViewTextBoxColumn { HeaderText = "App (process name)", FillWeight = 50 };
        var modeColumn = new DataGridViewComboBoxColumn { HeaderText = "Color space", FillWeight = 50, FlatStyle = FlatStyle.Flat };
        foreach (var (_, label) in ColorUtil.FixedMatchModes) modeColumn.Items.Add(label);
        _rules.Columns.Add(appColumn);
        _rules.Columns.Add(modeColumn);
        _rules.DefaultValuesNeeded += (_, e) => e.Row.Cells[1].Value = LabelFor(ColorMatchMode.Rec709Gamma24);
        foreach (var rule in current.AppRules)
            _rules.Rows.Add(rule.App, LabelFor(rule.Mode));
        layout.Controls.Add(_rules, 1, row);
        layout.Controls.Add(new Label
        {
            Text = "Used in Automatic mode. Apps not listed copy the screen value. The eyedropper's\n" +
                   "loupe shows the app name under the cursor, e.g. AfterFX, Photoshop, Illustrator.\n" +
                   "Select a row and press Delete to remove it.",
            AutoSize = true,
            ForeColor = Color.Gray,
            Margin = new Padding(3, 0, 3, 4),
        }, 1, row + 1);
        _colorMatch.SelectedIndexChanged += (_, _) => _rules.Enabled = SelectedMatchMode == ColorMatchMode.Auto;
        _rules.Enabled = SelectedMatchMode == ColorMatchMode.Auto;
        row += 2;

        layout.Controls.Add(new Label { Text = "History size:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 14, 10, 0) }, 0, row);
        _maxHistory = new NumericUpDown { Minimum = 10, Maximum = 5000, Increment = 10, Value = Math.Clamp(current.MaxHistory, 10, 5000), Width = 80, Margin = new Padding(3, 10, 3, 3) };
        layout.Controls.Add(_maxHistory, 1, row);

        var dataLink = new LinkLabel { Text = "Open data folder", AutoSize = true, Margin = new Padding(3, 14, 3, 3) };
        dataLink.LinkClicked += (_, _) =>
        {
            Directory.CreateDirectory(DataStore.Folder);
            Process.Start(new ProcessStartInfo { FileName = DataStore.Folder, UseShellExecute = true });
        };
        layout.Controls.Add(dataLink, 1, row + 1);

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 16, 0, 0),
        };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 85 };
        cancel.Click += (_, _) => Close(); // modeless dialog: DialogResult alone does not close it
        var ok = new Button { Text = "Save", Width = 85 };
        ok.Click += (_, _) => Save();
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        layout.Controls.Add(buttons, 0, row + 2);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    private int _nextRow = 2; // rows 0-1 hold the hotkey box and its hint

    private CheckBox AddCheck(TableLayoutPanel layout, string text, bool value)
    {
        var cb = new CheckBox { Text = text, Checked = value, AutoSize = true, Margin = new Padding(3, 4, 3, 4) };
        layout.Controls.Add(cb, 1, _nextRow++);
        return cb;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ActiveControl = _runOnStartup; // don't start in the hotkey box
    }

    private void Save()
    {
        var hotkey = _hotkey.Value;
        if (!_tryRegister(hotkey))
        {
            MessageBox.Show(this,
                $"Windows wouldn't register {hotkey}. It's probably already used by Windows or another app.\n\nPlease choose a different combination.",
                "HexPicker", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _hotkey.Focus();
            return;
        }

        Result.Hotkey = hotkey;
        Result.RunOnStartup = _runOnStartup.Checked;
        Result.IncludeHash = _includeHash.Checked;
        Result.Lowercase = _lowercase.Checked;
        Result.ShowNotification = _notify.Checked;
        Result.OpenWindowAfterPick = _openAfterPick.Checked;
        Result.MaxHistory = (int)_maxHistory.Value;
        Result.ColorMatch = SelectedMatchMode;
        _rules.EndEdit();
        Result.AppRules = new List<AppColorRule>();
        foreach (DataGridViewRow r in _rules.Rows)
        {
            if (r.IsNewRow) continue;
            string app = ColorUtil.StripExe(r.Cells[0].Value as string ?? "");
            if (app.Length == 0) continue;
            var mode = ColorUtil.FixedMatchModes.FirstOrDefault(m => m.Label == r.Cells[1].Value as string).Mode;
            Result.AppRules.Add(new AppColorRule { App = app, Mode = mode });
        }
        DialogResult = DialogResult.OK;
        Close();
    }

    private ColorMatchMode SelectedMatchMode => ColorUtil.MatchModes[Math.Max(0, _colorMatch.SelectedIndex)].Mode;

    private static string LabelFor(ColorMatchMode mode) =>
        ColorUtil.FixedMatchModes.FirstOrDefault(m => m.Mode == mode).Label ?? ColorUtil.FixedMatchModes.First().Label;

    public static AppSettings Clone(AppSettings s) =>
        JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(s))!;
}
