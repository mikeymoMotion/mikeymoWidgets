using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace HexPicker;

/// <summary>
/// Full-screen overlay covering every monitor. It shows a frozen screenshot, so any pixel from
/// any app (including games/video, menus and tooltips) can be picked, with a magnifier loupe.
/// Click / Enter = pick, Esc / right-click = cancel, arrow keys = nudge 1px (Shift = 10px).
/// </summary>
internal sealed class EyedropperForm : Form
{
    private const int Cells = 11;           // pixels shown across the loupe (odd)
    private const int Zoom = 12;            // magnification
    private const int LabelHeight = 48;
    private const int CursorOffset = 24;

    private readonly Bitmap _shot;
    private readonly Rectangle _virtual;    // virtual-screen bounds (all monitors), physical pixels
    private readonly Font _hexFont = new("Segoe UI", 11f, FontStyle.Bold, GraphicsUnit.Pixel);
    private readonly Font _hintFont = new("Segoe UI", 13f, FontStyle.Regular, GraphicsUnit.Pixel);
    private readonly Font _appFont = new("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Pixel);
    private readonly AppSettings _settings;
    private readonly WindowSnapshot _windows;
    private Point _pos;                      // cursor position in client coordinates
    private Rectangle _lastLoupe;

    /// <summary>The picked color as six hex digits, or null if cancelled.</summary>
    public string? PickedHex { get; private set; }

    public EyedropperForm(AppSettings settings)
    {
        _settings = settings;
        _virtual = SystemInformation.VirtualScreen;
        _shot = CaptureScreen(_virtual);
        _windows = WindowSnapshot.Capture(); // before our overlay exists, so it's the apps underneath

        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        Cursor = EyedropperCursor.Get();
        Text = "HexPicker Eyedropper";
        Bounds = _virtual;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
    }

    /// <summary>
    /// Copies every monitor into a bitmap. Uses GDI BitBlt directly (Graphics.CopyFromScreen
    /// rejects SourceCopy combined with CaptureBlt).
    /// </summary>
    private static Bitmap CaptureScreen(Rectangle area)
    {
        var bmp = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppRgb);
        using var g = Graphics.FromImage(bmp);
        IntPtr dest = g.GetHdc();
        IntPtr screen = Native.GetDC(IntPtr.Zero);
        try
        {
            if (!Native.BitBlt(dest, 0, 0, area.Width, area.Height, screen, area.X, area.Y,
                    Native.SRCCOPY | Native.CAPTUREBLT))
                throw new System.ComponentModel.Win32Exception();
        }
        finally
        {
            Native.ReleaseDC(IntPtr.Zero, screen);
            g.ReleaseHdc(dest);
        }
        return bmp;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Bounds = _virtual; // re-apply in case Windows adjusted it while showing
        Activate();
        Native.SetForegroundWindow(Handle);
        MoveTo(PointToClient(Cursor.Position));
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        // The overlay spans monitors with different scaling; never let WinForms rescale it.
        e.Cancel = true;
        base.OnDpiChanged(e);
        Bounds = _virtual;
    }

    // ---- Input -----------------------------------------------------------

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        MoveTo(e.Location);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) Pick(e.Location);
        else if (e.Button == MouseButtons.Right) Close();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var key = keyData & Keys.KeyCode;
        int step = (keyData & Keys.Shift) != 0 ? 10 : 1;
        switch (key)
        {
            case Keys.Escape:
                Close();
                return true;
            case Keys.Enter:
            case Keys.Space:
                Pick(_pos);
                return true;
            case Keys.Left: Nudge(-step, 0); return true;
            case Keys.Right: Nudge(step, 0); return true;
            case Keys.Up: Nudge(0, -step); return true;
            case Keys.Down: Nudge(0, step); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void Nudge(int dx, int dy)
    {
        var p = Cursor.Position;
        Cursor.Position = new Point(p.X + dx, p.Y + dy);
        MoveTo(PointToClient(Cursor.Position));
    }

    private void Pick(Point p)
    {
        var (_, mode) = SourceAt(p);
        PickedHex = ColorUtil.ToHex(ColorUtil.MatchDocument(Sample(p), mode));
        Close();
    }

    /// <summary>The app under a client point and the color space to convert from.</summary>
    private (string? App, ColorMatchMode Mode) SourceAt(Point p)
    {
        string? app = _windows.AppAt(new Point(p.X + _virtual.X, p.Y + _virtual.Y));
        return (app, ColorUtil.ResolveMode(_settings, app));
    }

    private Color Sample(Point p)
    {
        int x = Math.Clamp(p.X, 0, _shot.Width - 1);
        int y = Math.Clamp(p.Y, 0, _shot.Height - 1);
        return _shot.GetPixel(x, y);
    }

    private void MoveTo(Point p)
    {
        _pos = p;
        var loupe = LoupeRect(p);
        Invalidate(_lastLoupe);
        Invalidate(loupe);
        _lastLoupe = loupe;
    }

    // ---- Drawing ---------------------------------------------------------

    private Rectangle LoupeRect(Point p)
    {
        int size = Cells * Zoom + 2;
        var r = new Rectangle(p.X + CursorOffset, p.Y + CursorOffset, size, size + LabelHeight);

        // Keep the loupe on the monitor the cursor is on.
        var screen = Screen.FromPoint(new Point(p.X + _virtual.X, p.Y + _virtual.Y)).Bounds;
        screen.Offset(-_virtual.X, -_virtual.Y);
        if (r.Right > screen.Right) r.X = p.X - CursorOffset - r.Width;
        if (r.Bottom > screen.Bottom) r.Y = p.Y - CursorOffset - r.Height;
        r.X = Math.Max(r.X, screen.Left);
        r.Y = Math.Max(r.Y, screen.Top);
        return r;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var clip = e.ClipRectangle;
        g.DrawImage(_shot, clip, clip, GraphicsUnit.Pixel);
        DrawHint(g);
        DrawLoupe(g, _pos);
    }

    private void DrawHint(Graphics g)
    {
        const string hint = "Click to copy color  ·  Arrows to nudge  ·  Esc to cancel";
        var screen = Screen.PrimaryScreen?.Bounds ?? _virtual;
        screen.Offset(-_virtual.X, -_virtual.Y);
        var size = g.MeasureString(hint, _hintFont);
        var r = new RectangleF(screen.Left + (screen.Width - size.Width) / 2 - 12, screen.Top + 16, size.Width + 24, size.Height + 10);
        using var bg = new SolidBrush(Color.FromArgb(200, 20, 20, 20));
        g.FillRectangle(bg, r);
        g.DrawString(hint, _hintFont, Brushes.White, r.X + 12, r.Y + 5);
    }

    private void DrawLoupe(Graphics g, Point p)
    {
        var r = LoupeRect(p);
        int half = Cells / 2;
        var mag = new Rectangle(r.X + 1, r.Y + 1, Cells * Zoom, Cells * Zoom);

        g.FillRectangle(Brushes.Black, r);

        var oldInterp = g.InterpolationMode;
        var oldOffset = g.PixelOffsetMode;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(_shot, mag, new Rectangle(p.X - half, p.Y - half, Cells, Cells), GraphicsUnit.Pixel);
        g.InterpolationMode = oldInterp;
        g.PixelOffsetMode = oldOffset;

        // Faint pixel grid.
        using (var gridPen = new Pen(Color.FromArgb(40, 0, 0, 0)))
        {
            for (int i = 1; i < Cells; i++)
            {
                g.DrawLine(gridPen, mag.X + i * Zoom, mag.Y, mag.X + i * Zoom, mag.Bottom - 1);
                g.DrawLine(gridPen, mag.X, mag.Y + i * Zoom, mag.Right - 1, mag.Y + i * Zoom);
            }
        }

        // Highlight the center (picked) pixel.
        var center = new Rectangle(mag.X + half * Zoom, mag.Y + half * Zoom, Zoom, Zoom);
        g.DrawRectangle(Pens.Black, center.X - 1, center.Y - 1, center.Width + 1, center.Height + 1);
        g.DrawRectangle(Pens.White, center.X, center.Y, center.Width - 1, center.Height - 1);

        // Label with swatch + hex.
        var color = Sample(p);
        var label = new Rectangle(r.X, mag.Bottom + 1, r.Width, LabelHeight - 1);
        using (var labelBg = new SolidBrush(Color.FromArgb(30, 30, 30)))
            g.FillRectangle(labelBg, label);
        var swatch = new Rectangle(label.X + 6, label.Y + 6, 18, 18);
        using (var swatchBrush = new SolidBrush(color))
            g.FillRectangle(swatchBrush, swatch);
        g.DrawRectangle(Pens.White, swatch);
        var (app, mode) = SourceAt(p);
        g.DrawString("#" + ColorUtil.ToHex(ColorUtil.MatchDocument(color, mode)), _hexFont, Brushes.White, swatch.Right + 6, label.Y + 7);

        // Second line: where the color is coming from and how it's being converted.
        string source = (app ?? "Desktop") + " · " + (mode == ColorMatchMode.Off ? "screen value" : ColorUtil.MatchModeShortName(mode));
        var sourceRect = new RectangleF(label.X + 6, label.Y + 29, label.Width - 10, 16);
        using (var sourceBrush = new SolidBrush(Color.FromArgb(185, 185, 185)))
        using (var fmt = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            g.DrawString(source, _appFont, sourceBrush, sourceRect, fmt);

        g.DrawRectangle(Pens.White, r.X, r.Y, r.Width - 1, r.Height - 1);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _shot.Dispose();
            _hexFont.Dispose();
            _hintFont.Dispose();
            _appFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
