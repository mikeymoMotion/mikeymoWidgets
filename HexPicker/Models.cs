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
    public ColorMatchMode ColorMatch { get; set; } = ColorMatchMode.Auto;
    /// <summary>Used when <see cref="ColorMatch"/> is Auto: which color space each app's documents use.</summary>
    public List<AppColorRule> AppRules { get; set; } = AppColorRule.Defaults();
    /// <summary>Swatch tile size (grid) or row height (list) in History, in logical pixels.</summary>
    public int HistorySwatchSize { get; set; } = SwatchView.DefaultSize;
    /// <summary>Show History as a list with hex codes instead of tiles.</summary>
    public bool HistoryListView { get; set; }
    /// <summary>Swatch tile size (grid) or row height (list) in Palettes, in logical pixels.</summary>
    public int PaletteSwatchSize { get; set; } = SwatchView.DefaultSize;
    /// <summary>Show Palettes as a list with hex codes instead of tiles.</summary>
    public bool PaletteListView { get; set; }

    /// <summary>Pre-v3 shared view settings; read once for migration, then dropped.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? SwatchSize { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? ListView { get; set; }
    /// <summary>Bumped when a setting's default changes, so older settings files can be migrated.</summary>
    public int SettingsVersion { get; set; }
    public const int CurrentSettingsVersion = 3;
}

/// <summary>"Colors picked from this app are in this color space."</summary>
public sealed class AppColorRule
{
    /// <summary>Process name as shown in Task Manager's Details tab, with or without ".exe" (e.g. "AfterFX").</summary>
    public string App { get; set; } = "";
    public ColorMatchMode Mode { get; set; } = ColorMatchMode.Off;

    public static List<AppColorRule> Defaults() => new()
    {
        new AppColorRule { App = "AfterFX", Mode = ColorMatchMode.Rec709Gamma24 },
    };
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
    /// <summary>Detect the app under the cursor and use its rule (apps without a rule: Off).</summary>
    Auto = 3,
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
