namespace HexPicker;

public sealed class AppSettings
{
    public Hotkey Hotkey { get; set; } = Hotkey.Default;
    public bool RunOnStartup { get; set; }
    public bool IncludeHash { get; set; } = true;
    public bool Lowercase { get; set; }
    public bool ShowNotification { get; set; } = true;
    public bool OpenWindowAfterPick { get; set; }
    public int MaxHistory { get; set; } = 200;
    /// <summary>Converts on-screen colors back to a document color space's values when picking.</summary>
    public ColorMatchMode ColorMatch { get; set; } = ColorMatchMode.Off;
}

/// <summary>
/// The color space of the document the color is picked from. Design apps convert document colors
/// for display, so the screen pixel can differ from the value in the project; this undoes that.
/// All options share sRGB/Rec.709 primaries and differ only in their tone curve.
/// </summary>
public enum ColorMatchMode
{
    /// <summary>Copy exactly what is on screen.</summary>
    Off = 0,
    /// <summary>After Effects / Premiere "Rec.709 Gamma 2.4" (BT.1886) working space.</summary>
    Rec709Gamma24 = 1,
    /// <summary>Pure gamma 2.2 working spaces.</summary>
    Gamma22 = 2,
}

public sealed class ColorEntry
{
    /// <summary>Six uppercase hex digits, no leading '#'.</summary>
    public string Hex { get; set; } = "000000";
    public DateTime PickedAt { get; set; } = DateTime.Now;
}

public sealed class Palette
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Palette";
    /// <summary>Six uppercase hex digits each, no leading '#'.</summary>
    public List<string> Colors { get; set; } = new();
}

public sealed class AppData
{
    public AppSettings Settings { get; set; } = new();
    public List<ColorEntry> History { get; set; } = new();
    public List<Palette> Palettes { get; set; } = new();
}
