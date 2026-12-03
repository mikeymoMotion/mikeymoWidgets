using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace HexPicker;

/// <summary>
/// Builds an eyedropper mouse cursor at runtime (sized for the screen's DPI) whose hotspot is
/// the dropper's tip, so the pixel under the tip is the one that gets picked.
/// </summary>
internal static class EyedropperCursor
{
    private static Cursor? _cursor;

    public static Cursor Get()
    {
        if (_cursor != null) return _cursor;
        try
        {
            _cursor = Create();
        }
        catch (Exception)
        {
            _cursor = Cursors.Cross; // fall back rather than fail the pick
        }
        return _cursor;
    }

    private static Cursor Create()
    {
        float scale;
        using (var screen = Graphics.FromHwnd(IntPtr.Zero)) scale = screen.DpiX / 96f;
        int size = Math.Max(32, (int)Math.Round(32 * scale));
        float s = size / 32f;

        using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            g.ScaleTransform(s, s);
            // Draw along the x axis, then rotate so the tip sits at the bottom-left corner.
            g.TranslateTransform(1.5f, 30.5f);
            g.RotateTransform(-45f);

            using var outline = new Pen(Color.Black, 1.4f) { LineJoin = LineJoin.Round };
            using var glass = new SolidBrush(Color.White);
            using var collar = new SolidBrush(Color.FromArgb(150, 150, 150));
            using var bulb = new SolidBrush(Color.FromArgb(40, 40, 40));

            // Glass tube with a pointed tip at the origin.
            var tube = new[]
            {
                new PointF(0f, 0f), new PointF(5f, -1.6f), new PointF(22f, -2.6f),
                new PointF(22f, 2.6f), new PointF(5f, 1.6f),
            };
            g.FillPolygon(glass, tube);
            g.DrawPolygon(outline, tube);

            // Collar.
            var collarRect = new RectangleF(22f, -4.2f, 4.5f, 8.4f);
            g.FillRectangle(collar, collarRect);
            g.DrawRectangle(outline, collarRect.X, collarRect.Y, collarRect.Width, collarRect.Height);

            // Rubber bulb.
            using var bulbPath = new GraphicsPath();
            bulbPath.AddArc(26.5f, -5f, 10f, 10f, 270, 180);  // rounded end
            bulbPath.AddLine(31.5f, 5f, 26.5f, 5f);
            bulbPath.AddLine(26.5f, 5f, 26.5f, -5f);
            bulbPath.CloseFigure();
            g.FillPath(bulb, bulbPath);
            g.DrawPath(outline, bulbPath);
        }

        // Hotspot = the tip.
        return FromBitmap(bmp, (int)Math.Round(1.5f * s), (int)Math.Round(30.5f * s));
    }

    private static Cursor FromBitmap(Bitmap bmp, int hotX, int hotY)
    {
        IntPtr icon = bmp.GetHicon();
        try
        {
            if (!Native.GetIconInfo(icon, out var info)) return Cursors.Cross;
            info.fIcon = false;
            info.xHotspot = hotX;
            info.yHotspot = hotY;
            IntPtr cursor = Native.CreateIconIndirect(ref info);
            Native.DeleteObject(info.hbmColor);
            Native.DeleteObject(info.hbmMask);
            return cursor == IntPtr.Zero ? Cursors.Cross : new Cursor(cursor);
        }
        finally
        {
            Native.DestroyIcon(icon);
        }
    }
}
