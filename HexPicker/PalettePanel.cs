using System.Drawing.Drawing2D;

namespace HexPicker;

/// <summary>One palette ("category") card: a header with actions and a wrapping grid of swatches.</summary>
internal sealed class PalettePanel : Panel
{
    private readonly MainForm _host;
    private readonly float _scale;
    private readonly Label _title;
    private readonly Button _exportButton;
    private readonly Button _menuButton;
    private readonly List<SwatchControl> _swatches = new();
    private bool _dragOver;
    private bool _inLayout;

    public Palette Palette { get; }

    public PalettePanel(Palette palette, MainForm host, SwatchView view)
    {
        Palette = palette;
        _host = host;
        _scale = view.Scale;
        DoubleBuffered = true;
        BackColor = Color.White;
        Margin = new Padding(S(6), S(6), S(6), S(4));

        _title = new Label
        {
            Text = palette.Name,
            Font = new Font(host.Font.FontFamily, host.Font.Size + 1.5f, FontStyle.Bold),
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft,
            Cursor = Cursors.IBeam,
            BackColor = Color.Transparent,
        };
        host.ToolTip.SetToolTip(_title, "Double-click to rename");
        _title.DoubleClick += (_, _) => _host.RenamePalette(Palette);

        _exportButton = new Button { Text = "Export ▾", FlatStyle = FlatStyle.System, AutoSize = true };
        _exportButton.Click += (_, _) =>
            _host.ShowExportMenu(new[] { Palette }, Palette.Name, _exportButton, new Point(0, _exportButton.Height));

        _menuButton = new Button { Text = "•••", FlatStyle = FlatStyle.System, Width = S(36) };
        _menuButton.Click += (_, _) => ShowPaletteMenu();

        Controls.Add(_title);
        Controls.Add(_exportButton);
        Controls.Add(_menuButton);

        foreach (var hex in palette.Colors)
        {
            var swatch = new SwatchControl(hex, palette, view) { Font = host.Font };
            host.WireSwatch(swatch);
            host.ToolTip.SetToolTip(swatch, $"#{hex}   RGB {ColorUtil.ToRgbString(hex)}");
            _swatches.Add(swatch);
            Controls.Add(swatch);
        }

        WireDrop(this);
        foreach (Control c in Controls) WireDrop(c);
    }

    private int S(int v) => (int)Math.Round(v * _scale);

    /// <summary>Switches swatches between tiles/list rows or resizes them, without rebuilding.</summary>
    public void ApplyView(SwatchView view)
    {
        SuspendLayout();
        foreach (var s in _swatches) s.ApplyView(view);
        ResumeLayout(false);
        DoLayout();
        Invalidate();
    }

    private void ShowPaletteMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Rename…", null, (_, _) => _host.RenamePalette(Palette));
        menu.Items.Add("Copy all hex codes", null, (_, _) =>
            _host.CopyAndReport(string.Join(Environment.NewLine, Palette.Colors.Select(h => ColorUtil.Format(h, _host.Settings))),
                $"Copied {Palette.Colors.Count} colors"));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Move up", null, (_, _) => _host.Store.MovePalette(Palette, -1));
        menu.Items.Add("Move down", null, (_, _) => _host.Store.MovePalette(Palette, 1));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Delete palette…", null, (_, _) => _host.DeletePalette(Palette));
        menu.Closed += (_, _) => BeginInvoke(new Action(menu.Dispose));
        menu.Show(_menuButton, new Point(0, _menuButton.Height));
    }

    // ---- Layout -----------------------------------------------------------

    private int HeaderHeight => Math.Max(S(40), _exportButton.PreferredSize.Height + S(12));

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        DoLayout();
    }

    private void DoLayout()
    {
        if (_inLayout) return;
        _inLayout = true;
        try
        {
            int pad = S(10);
            int header = HeaderHeight;
            var btnSize = _exportButton.PreferredSize;
            int btnY = (header - btnSize.Height) / 2;

            _menuButton.SetBounds(Width - pad - _menuButton.Width, btnY, _menuButton.Width, btnSize.Height);
            _exportButton.SetBounds(_menuButton.Left - S(6) - btnSize.Width, btnY, btnSize.Width, btnSize.Height);
            _title.SetBounds(pad, 0, Math.Max(10, _exportButton.Left - pad - S(6)), header);

            int x = pad, y = header, rowBottom = header;
            int gap = S(6);
            foreach (var s in _swatches)
            {
                if (s.IsListRow)
                {
                    // One full-width row per color.
                    s.SetRowWidth(Width - pad * 2);
                    s.Location = new Point(pad, rowBottom == header ? header : rowBottom + S(2));
                    rowBottom = s.Bottom;
                    continue;
                }
                if (x + s.Width > Width - pad && x > pad)
                {
                    x = pad;
                    y = rowBottom + gap;
                }
                s.Location = new Point(x, y);
                x += s.Width + gap;
                rowBottom = Math.Max(rowBottom, y + s.Height);
            }

            int contentBottom = _swatches.Count == 0 ? header + S(44) : rowBottom;
            Height = contentBottom + pad;
        }
        finally
        {
            _inLayout = false;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using var pen = new Pen(_dragOver ? SystemColors.Highlight : Color.FromArgb(220, 220, 220), _dragOver ? 2f : 1f);
        g.DrawRectangle(pen, r);

        if (_swatches.Count == 0)
        {
            var hint = new Rectangle(S(10), HeaderHeight, Width - S(20), S(44));
            using var dash = new Pen(Color.FromArgb(190, 190, 190)) { DashStyle = DashStyle.Dash };
            g.DrawRectangle(dash, hint);
            TextRenderer.DrawText(g, "Drag colors here", Font, hint, Color.Gray,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    // ---- Drag & drop ------------------------------------------------------

    private void WireDrop(Control c)
    {
        c.AllowDrop = true;
        c.DragEnter += OnDragOverAny;
        c.DragOver += OnDragOverAny;
        c.DragLeave += (_, _) => SetDragOver(false);
        c.DragDrop += OnDropAny;
    }

    private void SetDragOver(bool value)
    {
        if (_dragOver == value) return;
        _dragOver = value;
        Invalidate();
    }

    private void OnDragOverAny(object? sender, DragEventArgs e)
    {
        e.Effect = _host.GetDropEffect(Palette, e);
        SetDragOver(e.Effect != DragDropEffects.None);
    }

    private void OnDropAny(object? sender, DragEventArgs e)
    {
        SetDragOver(false);
        _host.HandleDrop(Palette, IndexAt(new Point(e.X, e.Y)), e);
    }

    /// <summary>Insertion index for a drop at a screen point (-1 = end).</summary>
    private int IndexAt(Point screenPoint)
    {
        var p = PointToClient(screenPoint);
        for (int i = 0; i < _swatches.Count; i++)
        {
            var b = _swatches[i].Bounds;
            if (!b.Contains(p)) continue;
            bool before = _swatches[i].IsListRow ? p.Y < b.Top + b.Height / 2 : p.X < b.Left + b.Width / 2;
            return before ? i : i + 1;
        }
        return -1;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _title.Font.Dispose();
        base.Dispose(disposing);
    }
}
