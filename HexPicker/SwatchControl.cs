using System.Drawing.Drawing2D;

namespace HexPicker;

/// <summary>A clickable, draggable color tile with its hex code underneath.</summary>
internal sealed class SwatchControl : Control
{
    public const string DragFormat = "HexPicker.Swatch";

    private Point _mouseDownAt;
    private bool _pressed;
    private bool _hover;

    public string Hex { get; }
    /// <summary>Palette this swatch belongs to, or null for a history swatch.</summary>
    public Palette? Palette { get; }

    public event EventHandler? Clicked;

    public SwatchControl(string hex, Palette? palette, float scale)
    {
        Hex = hex;
        Palette = palette;
        Size = new Size((int)(76 * scale), (int)(78 * scale));
        Margin = new Padding((int)(4 * scale));
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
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

        int labelH = Font.Height + 6;
        var tile = new Rectangle(1, 1, Width - 3, Height - labelH - 2);
        var color = ColorUtil.FromHex(Hex);

        using (var path = RoundedRect(tile, Math.Max(4, Width / 12)))
        {
            using var brush = new SolidBrush(color);
            g.FillPath(brush, path);
            using var border = new Pen(_hover ? SystemColors.Highlight : Color.FromArgb(60, 0, 0, 0), _hover ? 2f : 1f);
            g.DrawPath(border, path);
        }

        var labelRect = new Rectangle(0, Height - labelH, Width, labelH);
        TextRenderer.DrawText(g, "#" + Hex, Font, labelRect, ForeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    private static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        int d = radius * 2;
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
