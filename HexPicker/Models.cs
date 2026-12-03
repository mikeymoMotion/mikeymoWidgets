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
