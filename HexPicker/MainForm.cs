namespace HexPicker;

/// <summary>History of picked colors (left) and user palettes/categories (right).</summary>
internal sealed class MainForm : Form
{
    private readonly Action _requestPick;
    private readonly Action _openSettings;

    private readonly ToolStripButton _pickButton;
    private readonly FlowLayoutPanel _historyFlow;
    private readonly FlowLayoutPanel _palettesFlow;
    private readonly Label _historyCount;
    private readonly ToolStripStatusLabel _status;
    private readonly System.Windows.Forms.Timer _statusTimer;
    private readonly SplitContainer _split;
    private bool _splitInitialized;

    public DataStore Store { get; }
    public AppSettings Settings => Store.Data.Settings;
    public ToolTip ToolTip { get; } = new();

    /// <summary>When false, closing the window just hides it to the tray.</summary>
    public bool AllowClose { get; set; }

    private float UiScale => DeviceDpi / 96f;

    private SwatchView HistoryView => new(Settings.HistoryListView, Settings.HistorySwatchSize, UiScale);
    private SwatchView PaletteView => new(Settings.PaletteListView, Settings.PaletteSwatchSize, UiScale);

    private readonly System.Windows.Forms.Timer _viewSaveTimer;

    public MainForm(DataStore store, Action requestPick, Action openSettings)
    {
        Store = store;
        _requestPick = requestPick;
        _openSettings = openSettings;

        Text = "HexPicker";
        Icon = AppIcon.Window;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(980, 620);
        MinimumSize = new Size(640, 400);
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;

        // ---- Toolbar ----
        var toolbar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Padding = new Padding(6, 4, 6, 4) };
        _pickButton = new ToolStripButton("Pick color") { Font = new Font(Font, FontStyle.Bold) };
        _pickButton.Click += (_, _) => _requestPick();
        var newPalette = new ToolStripButton("New palette");
        newPalette.Click += (_, _) => CreatePaletteInteractive();
        var exportAll = new ToolStripButton("Export all palettes ▾");
        exportAll.Click += (_, _) =>
        {
            var nonEmpty = Store.Data.Palettes.Where(p => p.Colors.Count > 0).ToList();
            if (nonEmpty.Count == 0)
            {
                ShowStatus("Nothing to export yet. Drag some colors into a palette first.");
                return;
            }
            ShowExportMenu(nonEmpty, "HexPicker Palettes", toolbar, new Point(exportAll.Bounds.Left, exportAll.Bounds.Bottom));
        };
        var settings = new ToolStripButton("Settings") { Alignment = ToolStripItemAlignment.Right };
        settings.Click += (_, _) => _openSettings();

        _viewSaveTimer = new System.Windows.Forms.Timer { Interval = 700 };
        _viewSaveTimer.Tick += (_, _) =>
        {
            _viewSaveTimer.Stop();
            try { Store.Save(); } catch { /* view prefs are not critical */ }
        };

        toolbar.Items.AddRange(new ToolStripItem[] { _pickButton, new ToolStripSeparator(), newPalette, exportAll, settings });

        // ---- History (left) ----
        var historyView = MakeViewControls(Settings.HistorySwatchSize, Settings.HistoryListView, (size, list) =>
        {
            Settings.HistorySwatchSize = size;
            Settings.HistoryListView = list;
            ApplyHistoryView();
        });
        var historyHeader = MakeHeader("History", out _historyCount, historyView);
        var historyMenu = new Button { Text = "•••", FlatStyle = FlatStyle.System, Width = 40, Dock = DockStyle.Right };
        historyMenu.Click += (_, _) => ShowHistoryMenu(historyMenu);
        historyHeader.Controls.Add(historyMenu);

        _historyFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            WrapContents = true,
            BackColor = Color.White,
            Padding = new Padding(6),
        };
        _historyFlow.Resize += (_, _) => SizeHistoryRows();

        // ---- Palettes (right) ----
        var paletteView = MakeViewControls(Settings.PaletteSwatchSize, Settings.PaletteListView, (size, list) =>
        {
            Settings.PaletteSwatchSize = size;
            Settings.PaletteListView = list;
            ApplyPaletteView();
        });
        var palettesHeader = MakeHeader("Palettes", out _, paletteView);
        var addPalette = new Button { Text = "+ New", FlatStyle = FlatStyle.System, AutoSize = true, Dock = DockStyle.Right };
        addPalette.Click += (_, _) => CreatePaletteInteractive();
        palettesHeader.Controls.Add(addPalette);

        _palettesFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Color.FromArgb(243, 243, 243),
            Padding = new Padding(4),
            AllowDrop = true,
        };
        _palettesFlow.Resize += (_, _) => SizePalettePanels();
        // Dropping onto empty space in the palettes area creates a new palette.
        _palettesFlow.DragEnter += (_, e) => e.Effect = HasSwatch(e) ? DragDropEffects.Copy : DragDropEffects.None;
        _palettesFlow.DragOver += (_, e) => e.Effect = HasSwatch(e) ? DragDropEffects.Copy : DragDropEffects.None;
        _palettesFlow.DragDrop += (_, e) =>
        {
            if (SwatchControl.TryReadPayload(e.Data, out var hex, out string? _fromPalette))
                Store.CreatePalette(null, new[] { hex });
        };

        _split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterWidth = 6,
            FixedPanel = FixedPanel.None,
        };
        _split.Panel1.Controls.Add(_historyFlow);
        _split.Panel1.Controls.Add(historyHeader);
        _split.Panel2.Controls.Add(_palettesFlow);
        _split.Panel2.Controls.Add(palettesHeader);

        // ---- Status bar ----
        var statusStrip = new StatusStrip { SizingGrip = true };
        _status = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        statusStrip.Items.Add(_status);
        _statusTimer = new System.Windows.Forms.Timer { Interval = 4000 };
        _statusTimer.Tick += (_, _) => { _statusTimer.Stop(); _status.Text = DefaultStatus; };

        Controls.Add(_split);
        Controls.Add(toolbar);
        Controls.Add(statusStrip);

        Store.Changed += OnStoreChanged;
        RefreshHotkeyLabel();
        _status.Text = DefaultStatus;
    }

    private const string DefaultStatus =
        "Click a swatch to copy it  ·  Drag swatches into palettes (hold Ctrl to copy between palettes)  ·  Right-click for more";

    /// <summary>Size slider + Grid/List toggle for one side. <paramref name="changed"/> gets (size, list).</summary>
    private Control MakeViewControls(int size, bool list, Action<int, bool> changed)
    {
        var strip = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Margin = Padding.Empty,
            Padding = new Padding(0, 0, 6, 0),
        };
        var slider = new TrackBar
        {
            Minimum = SwatchView.MinSize,
            Maximum = SwatchView.MaxSize,
            SmallChange = 4,
            LargeChange = 16,
            TickStyle = TickStyle.None,
            AutoSize = false,
            Width = 90,
            Height = 24,
            Margin = new Padding(0),
            Value = Math.Clamp(size, SwatchView.MinSize, SwatchView.MaxSize),
        };
        var grid = new RadioButton { Text = "▦", Appearance = Appearance.Button, Width = 28, Height = 24, TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(4, 0, 0, 0), Checked = !list };
        var listButton = new RadioButton { Text = "☰", Appearance = Appearance.Button, Width = 28, Height = 24, TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(0), Checked = list };
        ToolTip.SetToolTip(slider, "Swatch size (row height in list view)");
        ToolTip.SetToolTip(grid, "Grid: color tiles");
        ToolTip.SetToolTip(listButton, "List: colors with hex codes");

        slider.ValueChanged += (_, _) => changed(slider.Value, listButton.Checked);
        listButton.CheckedChanged += (_, _) => changed(slider.Value, listButton.Checked);

        strip.Controls.Add(slider);
        strip.Controls.Add(grid);
        strip.Controls.Add(listButton);
        return strip;
    }

    private static Panel MakeHeader(string text, out Label countLabel, Control viewControls)
    {
        var header = new Panel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(10, 6, 8, 6), BackColor = SystemColors.Control };
        countLabel = new Label { Dock = DockStyle.Left, AutoSize = true, ForeColor = Color.Gray, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 5, 0, 0) };
        var title = new Label
        {
            Text = text,
            Dock = DockStyle.Left,
            AutoSize = true,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
        };
        header.Controls.Add(viewControls); // added before the header's own buttons, so those stay outermost
        header.Controls.Add(countLabel);
        header.Controls.Add(title);
        return header;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (!_splitInitialized)
        {
            _splitInitialized = true;
            _split.SplitterDistance = (int)(_split.Width * 0.42);
            // Built after the form has auto-scaled, because swatches are sized for the DPI themselves.
            RebuildAll();
        }
    }

    public void RefreshHotkeyLabel()
    {
        _pickButton.Text = $"Pick color  ({Settings.Hotkey})";
    }

    private void OnStoreChanged(object? sender, EventArgs e)
    {
        if (IsDisposed || !_splitInitialized) return;
        RefreshHotkeyLabel();
        RebuildAll();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        BeginInvoke(new Action(RebuildAll));
    }

    // ---- Building the swatch views ---------------------------------------

    public void RebuildAll()
    {
        RebuildHistory();
        RebuildPalettes();
    }

    private void RebuildHistory()
    {
        var scroll = _historyFlow.AutoScrollPosition;
        _historyFlow.SuspendLayout();
        DisposeChildren(_historyFlow);

        if (Store.Data.History.Count == 0)
        {
            _historyFlow.Controls.Add(new Label
            {
                AutoSize = true,
                ForeColor = Color.Gray,
                Padding = new Padding(8),
                Text = $"No colors yet.\n\nPress {Settings.Hotkey} anywhere (or click \"Pick color\")\nand click on any pixel on screen.",
            });
        }
        else
        {
            foreach (var entry in Store.Data.History)
            {
                var swatch = new SwatchControl(entry.Hex, null, HistoryView) { Font = Font };
                WireSwatch(swatch);
                ToolTip.SetToolTip(swatch, $"#{entry.Hex}   RGB {ColorUtil.ToRgbString(entry.Hex)}\nPicked {entry.PickedAt:g}");
                _historyFlow.Controls.Add(swatch);
            }
        }

        _historyCount.Text = Store.Data.History.Count == 0 ? "" : $"({Store.Data.History.Count})";
        SizeHistoryRows();
        _historyFlow.ResumeLayout();
        _historyFlow.AutoScrollPosition = new Point(-scroll.X, -scroll.Y);
    }

    private void RebuildPalettes()
    {
        var scroll = _palettesFlow.AutoScrollPosition;
        _palettesFlow.SuspendLayout();
        DisposeChildren(_palettesFlow);

        if (Store.Data.Palettes.Count == 0)
        {
            _palettesFlow.Controls.Add(new Label
            {
                AutoSize = true,
                ForeColor = Color.Gray,
                Padding = new Padding(8),
                Text = "No palettes yet.\n\nDrag a color from History and drop it here to start a palette,\nor click \"+ New\".",
            });
        }
        else
        {
            foreach (var palette in Store.Data.Palettes)
                _palettesFlow.Controls.Add(new PalettePanel(palette, this, PaletteView) { Font = Font });
        }

        SizePalettePanels();
        _palettesFlow.ResumeLayout();
        _palettesFlow.AutoScrollPosition = new Point(-scroll.X, -scroll.Y);
    }

    private void SizePalettePanels()
    {
        int width = _palettesFlow.ClientSize.Width - _palettesFlow.Padding.Horizontal;
        foreach (Control c in _palettesFlow.Controls)
        {
            if (c is PalettePanel p) p.Width = Math.Max(100, width - p.Margin.Horizontal);
        }
    }

    /// <summary>In list view, makes each history row span the panel.</summary>
    private void SizeHistoryRows()
    {
        if (!Settings.HistoryListView) return;
        // Always leave room for the scrollbar so rows don't flip width as it appears/disappears.
        int scrollbar = _historyFlow.VerticalScroll.Visible ? 0 : SystemInformation.VerticalScrollBarWidth;
        int width = _historyFlow.ClientSize.Width - _historyFlow.Padding.Horizontal - scrollbar;
        foreach (Control c in _historyFlow.Controls)
            if (c is SwatchControl s) s.SetRowWidth(Math.Max(60, width - s.Margin.Horizontal));
    }

    // ---- View (size / grid / list) ---------------------------------------

    /// <summary>Resizes / re-lays-out History swatches for its current view (no rebuild).</summary>
    private void ApplyHistoryView()
    {
        var view = HistoryView;
        _historyFlow.SuspendLayout();
        foreach (Control c in _historyFlow.Controls)
            if (c is SwatchControl s) s.ApplyView(view);
        SizeHistoryRows();
        _historyFlow.ResumeLayout();
        SaveViewSoon();
    }

    /// <summary>Resizes / re-lays-out palette swatches for their current view (no rebuild).</summary>
    private void ApplyPaletteView()
    {
        var view = PaletteView;
        _palettesFlow.SuspendLayout();
        foreach (Control c in _palettesFlow.Controls)
            if (c is PalettePanel p) p.ApplyView(view);
        _palettesFlow.ResumeLayout();
        SaveViewSoon();
    }

    /// <summary>Saves view prefs shortly after the last change (the slider fires many times while dragging).</summary>
    private void SaveViewSoon()
    {
        _viewSaveTimer.Stop();
        _viewSaveTimer.Start();
    }

    private static void DisposeChildren(Control parent)
    {
        var children = parent.Controls.Cast<Control>().ToList();
        parent.Controls.Clear();
        foreach (var c in children) c.Dispose();
    }

    /// <summary>Hooks up click-to-copy and the right-click menu on a swatch.</summary>
    public void WireSwatch(SwatchControl swatch)
    {
        swatch.Clicked += (_, _) => CopyAndReport(ColorUtil.Format(swatch.Hex, Settings));
        swatch.MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Right) ShowSwatchMenu(swatch, e.Location);
        };
    }

    // ---- Menus -----------------------------------------------------------

    private void ShowSwatchMenu(SwatchControl swatch, Point at)
    {
        string hex = swatch.Hex;
        var menu = new ContextMenuStrip();
        menu.Items.Add($"Copy {ColorUtil.Format(hex, Settings)}", null, (_, _) => CopyAndReport(ColorUtil.Format(hex, Settings)));
        menu.Items.Add($"Copy RGB ({ColorUtil.ToRgbString(hex)})", null, (_, _) => CopyAndReport(ColorUtil.ToRgbString(hex)));

        var addTo = new ToolStripMenuItem("Add to palette");
        foreach (var p in Store.Data.Palettes)
        {
            if (p == swatch.Palette) continue;
            var target = p;
            addTo.DropDownItems.Add(p.Name, null, (_, _) => Store.PlaceColor(target, hex));
        }
        if (addTo.DropDownItems.Count > 0) addTo.DropDownItems.Add(new ToolStripSeparator());
        addTo.DropDownItems.Add("New palette…", null, (_, _) => CreatePaletteInteractive(hex));
        menu.Items.Add(addTo);

        menu.Items.Add(new ToolStripSeparator());
        if (swatch.Palette is { } palette)
            menu.Items.Add("Remove from palette", null, (_, _) => Store.RemoveFromPalette(palette, hex));
        else
            menu.Items.Add("Remove from history", null, (_, _) => Store.RemoveFromHistory(hex));

        menu.Closed += (_, _) => BeginInvoke(new Action(menu.Dispose));
        menu.Show(swatch, at);
    }

    private void ShowHistoryMenu(Control anchor)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Save history as a palette", null, (_, _) =>
        {
            if (Store.Data.History.Count == 0) return;
            Store.CreatePalette($"History {DateTime.Now:yyyy-MM-dd}", Store.Data.History.Select(h => h.Hex));
        });
        var exportItem = new ToolStripMenuItem("Export history");
        foreach (var f in PaletteExporter.Formats)
        {
            var format = f;
            exportItem.DropDownItems.Add(f.Label, null, (_, _) =>
                ExportPalettes(new[] { new Palette { Name = "HexPicker History", Colors = Store.Data.History.Select(h => h.Hex).ToList() } },
                    "HexPicker History", format));
        }
        exportItem.Enabled = Store.Data.History.Count > 0;
        menu.Items.Add(exportItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Clear history…", null, (_, _) =>
        {
            if (Store.Data.History.Count == 0) return;
            if (MessageBox.Show(this, "Remove all colors from history? Palettes are not affected.", "HexPicker",
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK)
                Store.ClearHistory();
        });
        menu.Closed += (_, _) => BeginInvoke(new Action(menu.Dispose));
        menu.Show(anchor, new Point(0, anchor.Height));
    }

    public void ShowExportMenu(IReadOnlyList<Palette> palettes, string suggestedName, Control anchor, Point at)
    {
        var menu = new ContextMenuStrip();
        foreach (var f in PaletteExporter.Formats)
        {
            var format = f;
            menu.Items.Add(f.Label, null, (_, _) => ExportPalettes(palettes, suggestedName, format));
        }
        menu.Closed += (_, _) => BeginInvoke(new Action(menu.Dispose));
        menu.Show(anchor, at);
    }

    private void ExportPalettes(IReadOnlyList<Palette> palettes, string suggestedName, FormatInfo format)
    {
        if (palettes.All(p => p.Colors.Count == 0))
        {
            ShowStatus("That palette is empty. Drag some colors into it first.");
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Title = "Export palette",
            Filter = format.Filter,
            DefaultExt = format.Extension,
            AddExtension = true,
            FileName = SafeFileName(suggestedName) + "." + format.Extension,
            OverwritePrompt = true,
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            PaletteExporter.Export(dialog.FileName, format.Format, palettes);
            ShowStatus($"Exported to {dialog.FileName}");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Export failed:\n\n" + ex.Message, "HexPicker", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static string SafeFileName(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return string.IsNullOrWhiteSpace(name) ? "palette" : name.Trim();
    }

    // ---- Palette actions ---------------------------------------------------

    private void CreatePaletteInteractive(string? firstColor = null)
    {
        string? name = PromptForm.Ask(this, "New palette", "Palette name:", "");
        if (name == null) return;
        Store.CreatePalette(name, firstColor == null ? null : new[] { firstColor });
    }

    public void RenamePalette(Palette palette)
    {
        string? name = PromptForm.Ask(this, "Rename palette", "Palette name:", palette.Name);
        if (name != null) Store.RenamePalette(palette, name);
    }

    public void DeletePalette(Palette palette)
    {
        if (MessageBox.Show(this, $"Delete the palette \"{palette.Name}\"?", "HexPicker",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK)
            Store.DeletePalette(palette);
    }

    // ---- Drag & drop into palettes ---------------------------------------

    private static bool HasSwatch(DragEventArgs e) => e.Data?.GetDataPresent(SwatchControl.DragFormat) == true;

    private static bool CtrlHeld(DragEventArgs e) => (e.KeyState & 8) != 0;

    public DragDropEffects GetDropEffect(Palette target, DragEventArgs e)
    {
        if (!SwatchControl.TryReadPayload(e.Data, out _, out var fromId)) return DragDropEffects.None;
        if (fromId == null) return DragDropEffects.Copy;               // from history
        if (fromId == target.Id) return DragDropEffects.Move;          // reorder
        return CtrlHeld(e) ? DragDropEffects.Copy : DragDropEffects.Move; // between palettes
    }

    public void HandleDrop(Palette target, int index, DragEventArgs e)
    {
        if (!SwatchControl.TryReadPayload(e.Data, out var hex, out var fromId)) return;
        var from = Store.FindPalette(fromId);
        bool move = from != null && from != target && !CtrlHeld(e);
        // Defer so the drag operation finishes before the source swatch gets rebuilt/disposed.
        BeginInvoke(new Action(() => Store.PlaceColor(target, hex, index, from, move)));
    }

    // ---- Status / clipboard -----------------------------------------------

    public void CopyAndReport(string text, string? message = null)
    {
        ShowStatus(ColorUtil.CopyToClipboard(text) ? message ?? $"Copied {text}" : "Couldn't access the clipboard. Try again.");
    }

    public void ShowStatus(string message)
    {
        _status.Text = message;
        _statusTimer.Stop();
        _statusTimer.Start();
    }

    // ---- Window behaviour ---------------------------------------------------

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape) Hide();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!AllowClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Store.Changed -= OnStoreChanged;
            _statusTimer.Dispose();
            if (_viewSaveTimer.Enabled) { try { Store.Save(); } catch { } }
            _viewSaveTimer.Dispose();
            ToolTip.Dispose();
        }
        base.Dispose(disposing);
    }
}
