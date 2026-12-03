using System.Drawing.Drawing2D;

namespace HexPicker;

/// <summary>How swatches are displayed: tiles of a given size, or list rows.</summary>
internal readonly record struct SwatchView(bool List, int Size, float Scale)
{
    public const int MinSize = 32;
    public const int MaxSize = 160;
    public const int DefaultSize = 76;

    /// <summary>Tile edge in device pixels.</summary>
    public int TilePixels => (int)Math.Round(Math.Clamp(Size, MinSize, MaxSize) * Scale);

    /// <summary>List row height in device pixels (follows the size slider too).</summary>
    public int RowPixels => (int)Math.Round(Math.Clamp(Size * 0.4, 22, 64) * Scale);
}

/// <summary>A clickable, draggable color tile (or list row) with its hex code.</summary>
internal sealed class SwatchControl : Control
{
    public const string DragFormat = "HexPicker.Swatch";

    private Point _mouseDownAt;
    private bool _pressed;
    private bool _hover;
    private SwatchView _view;

    public string Hex { get; }
    /// <summary>Palette this swatch belongs to, or null for a history swatch.</summary>
    public Palette? Palette { get; }

    public bool IsListRow => _view.List;

    public event EventHandler? Clicked;

    public SwatchControl(string hex, Palette? palette, SwatchView view)
    {
        Hex = hex;
        Palette = palette;
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        ApplyView(view);
    }

    private int LabelHeight => Font.Height + 6;

    /// <summary>Resizes for a new view. In list mode the container sets the width via <see cref="SetRowWidth"/>.</summary>
    public void ApplyView(SwatchView view)
    {
        _view = view;
        Margin = new Padding((int)Math.Round((view.List ? 1 : 4) * view.Scale));
        if (view.List)
            Height = view.RowPixels;
        else
            Size = new Size(view.TilePixels, view.TilePixels + (ShowTileLabel ? LabelHeight : 0));
        Invalidate();
    }

    public void SetRowWidth(int width)
    {
        if (_view.List && width > 0 && Width != width) Width = width;
    }

    /// <summary>Tiles too small to fit the hex code drop the label (it's in the tooltip).</summary>
    private bool ShowTileLabel => _view.TilePixels >= TextRenderer.MeasureText("#" + Hex, Font).Width + 4;

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        ApplyView(_view);
    }

    /// <summary>Encodes a drag payload as "HEX|paletteId" (paletteId empty for history).</summary>
    public static string MakePayload(string hex, Palette? from) => hex + "|" + (from?.Id ?? "");

    public static bool TryReadPayload(IDataObject? data, out string hex, out string? paletteId)
    {
        hex = "";
        paletteId = null;
        if (data?.GetData(DragFormat) is not string s) return false;
        var parts = s.Split('|');
        hex = parts[0];
        paletteId = parts.Length > 1 && parts[1].Length > 0 ? parts[1] : null;
        return hex.Length == 6;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? SystemColors.Control);
        if (_view.List) PaintRow(g);
        else PaintTile(g);
    }

    private void PaintTile(Graphics g)
    {
        bool label = ShowTileLabel;
        int labelH = label ? LabelHeight : 0;
        var tile = new Rectangle(1, 1, Width - 3, Height - labelH - 3);
        DrawChip(g, tile, Math.Max(3, Width / 12));

        if (label)
        {
            var labelRect = new Rectangle(0, Height - labelH, Width, labelH);
            TextRenderer.DrawText(g, "#" + Hex, Font, labelRect, ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    private void PaintRow(Graphics g)
    {
        if (_hover)
        {
            using var hoverBrush = new SolidBrush(Color.FromArgb(235, 242, 252));
            g.FillRectangle(hoverBrush, ClientRectangle);
        }

        int pad = Math.Max(2, Height / 8);
        int chip = Height - pad * 2;
        DrawChip(g, new Rectangle(pad, pad, chip * 2, chip), Math.Max(2, chip / 6));

        int x = pad + chip * 2 + pad * 3;
        using var bold = new Font(Font, FontStyle.Bold);
        string hexText = "#" + Hex;
        var hexSize = TextRenderer.MeasureText(hexText, bold);
        TextRenderer.DrawText(g, hexText, bold, new Rectangle(x, 0, hexSize.Width, Height), ForeColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        x += hexSize.Width + pad * 3;
        TextRenderer.DrawText(g, "RGB " + ColorUtil.ToRgbString(Hex), Font, new Rectangle(x, 0, Math.Max(0, Width - x - pad), Height),
            Color.Gray, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
    }

    private void DrawChip(Graphics g, Rectangle r, int radius)
    {
        if (r.Width <= 2 || r.Height <= 2) return;
        using var path = RoundedRect(r, Math.Min(radius, Math.Min(r.Width, r.Height) / 2));
        using var brush = new SolidBrush(ColorUtil.FromHex(Hex));
        g.FillPath(brush, path);
        bool highlight = _hover && !_view.List;
        using var border = new Pen(highlight ? SystemColors.Highlight : Color.FromArgb(60, 0, 0, 0), highlight ? 2f : 1f);
        g.DrawPath(border, path);
    }

    private static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        int d = Math.Max(1, radius * 2);
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hover = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        _pressed = true;
        _mouseDownAt = e.Location;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_pressed || e.Button != MouseButtons.Left) return;

        var drag = SystemInformation.DragSize;
        if (Math.Abs(e.X - _mouseDownAt.X) < drag.Width && Math.Abs(e.Y - _mouseDownAt.Y) < drag.Height) return;

        _pressed = false;
        var data = new DataObject();
        data.SetData(DragFormat, MakePayload(Hex, Palette));
        data.SetText("#" + Hex); // so it can also be dropped into text fields in other apps
        DoDragDrop(data, DragDropEffects.Copy | DragDropEffects.Move);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_pressed && e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location))
            Clicked?.Invoke(this, EventArgs.Empty);
        _pressed = false;
    }
}
