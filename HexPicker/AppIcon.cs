namespace HexPicker;

internal static class AppIcon
{
    private static Icon? _large;
    private static Icon? _small;

    /// <summary>Icon for windows (title bar / taskbar).</summary>
    public static Icon Window => _large ??= Load(new Size(32, 32));

    /// <summary>Icon sized for the notification area.</summary>
    public static Icon Tray => _small ??= Load(SystemInformation.SmallIconSize);

    private static Icon Load(Size size)
    {
        using var stream = typeof(AppIcon).Assembly.GetManifestResourceStream("HexPicker.app.ico");
        return stream == null ? SystemIcons.Application : new Icon(stream, size);
    }
}
