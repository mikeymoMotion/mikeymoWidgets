using System.Globalization;
using System.Runtime.InteropServices;

namespace HexPicker;

internal static class ColorUtil
{
    public static string ToHex(Color c) => $"{c.R:X2}{c.G:X2}{c.B:X2}";

    public static Color FromHex(string hex)
    {
        hex = Normalize(hex);
        int v = int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return Color.FromArgb(255, (v >> 16) & 0xFF, (v >> 8) & 0xFF, v & 0xFF);
    }

    public static string Normalize(string hex) => hex.Trim().TrimStart('#').ToUpperInvariant();

    /// <summary>Formats a hex color the way the user asked for in Settings.</summary>
    public static string Format(string hex, AppSettings s)
    {
        hex = Normalize(hex);
        if (s.Lowercase) hex = hex.ToLowerInvariant();
        return s.IncludeHash ? "#" + hex : hex;
    }

    public static string ToRgbString(string hex)
    {
        var c = FromHex(hex);
        return $"{c.R}, {c.G}, {c.B}";
    }

    /// <summary>Black or white, whichever reads better on top of the color.</summary>
    public static Color ContrastText(Color c)
    {
        double luminance = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255;
        return luminance > 0.6 ? Color.Black : Color.White;
    }

    public static bool CopyToClipboard(string text)
    {
        try
        {
            // Retries for a short while if another app has the clipboard open.
            Clipboard.SetDataObject(text, true, 10, 50);
            return true;
        }
        catch (ExternalException)
        {
            return false;
        }
    }

    public static Bitmap MakeSwatchImage(string hex, int size)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        using var brush = new SolidBrush(FromHex(hex));
        g.FillRectangle(brush, 0, 0, size, size);
        g.DrawRectangle(Pens.Gray, 0, 0, size - 1, size - 1);
        return bmp;
    }
}
