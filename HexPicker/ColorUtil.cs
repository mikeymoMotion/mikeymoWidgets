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

    public static readonly (ColorMatchMode Mode, string Label)[] MatchModes =
    {
        (ColorMatchMode.Auto, "Automatic — based on the app you pick from"),
        (ColorMatchMode.Off, "Off — copy exactly what's on screen"),
        (ColorMatchMode.Rec709Gamma24, "Rec.709 Gamma 2.4 (After Effects / Premiere)"),
        (ColorMatchMode.Gamma22, "Gamma 2.2"),
    };

    public static string MatchModeShortName(ColorMatchMode mode) => mode switch
    {
        ColorMatchMode.Rec709Gamma24 => "Rec.709 Gamma 2.4",
        ColorMatchMode.Gamma22 => "Gamma 2.2",
        ColorMatchMode.Auto => "Automatic",
        _ => "Off",
    };

    /// <summary>The fixed (non-automatic) color spaces, for per-app rules.</summary>
    public static IEnumerable<(ColorMatchMode Mode, string Label)> FixedMatchModes =>
        MatchModes.Where(m => m.Mode != ColorMatchMode.Auto);

    /// <summary>The color space to use for a pixel picked from <paramref name="app"/>.</summary>
    public static ColorMatchMode ResolveMode(AppSettings settings, string? app)
    {
        if (settings.ColorMatch != ColorMatchMode.Auto) return settings.ColorMatch;
        if (string.IsNullOrEmpty(app)) return ColorMatchMode.Off;
        var rule = settings.AppRules.FirstOrDefault(r =>
            string.Equals(StripExe(r.App), app, StringComparison.OrdinalIgnoreCase));
        return rule == null || rule.Mode == ColorMatchMode.Auto ? ColorMatchMode.Off : rule.Mode;
    }

    public static string StripExe(string app)
    {
        app = app.Trim();
        return app.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? app[..^4] : app;
    }

    /// <summary>
    /// Converts a screen (sRGB) pixel into the value it has in a document of the given color space,
    /// i.e. undoes the app's document-to-display conversion. Very dark values (below ~20/255) may be
    /// off by a step or two because the screen has fewer distinct shades there.
    /// </summary>
    public static Color MatchDocument(Color screen, ColorMatchMode mode)
    {
        double gamma = mode switch
        {
            ColorMatchMode.Rec709Gamma24 => 2.4,
            ColorMatchMode.Gamma22 => 2.2,
            _ => 0,
        };
        if (gamma == 0) return screen;

        int Channel(byte v)
        {
            double s = v / 255.0;
            double linear = s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); // sRGB decode
            return (int)Math.Round(255 * Math.Pow(linear, 1 / gamma));
        }

        return Color.FromArgb(255, Channel(screen.R), Channel(screen.G), Channel(screen.B));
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
