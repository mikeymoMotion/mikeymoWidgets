using System.Text.Json;

namespace HexPicker;

/// <summary>Loads and saves history, palettes and settings as JSON in %APPDATA%\HexPicker.</summary>
internal sealed class DataStore
{
    public static string Folder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HexPicker");

    private static string FilePath => Path.Combine(Folder, "hexpicker.json");

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public AppData Data { get; private set; } = new();
    public bool IsFirstRun { get; private set; }

    /// <summary>Raised after any change to history or palettes.</summary>
    public event EventHandler? Changed;

    public void Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                IsFirstRun = true;
                return;
            }
            Data = JsonSerializer.Deserialize<AppData>(File.ReadAllText(FilePath), JsonOptions) ?? new AppData();
        }
        catch (Exception)
        {
            // Keep a copy of the unreadable file rather than silently losing it.
            try { File.Copy(FilePath, FilePath + ".corrupt.bak", true); } catch { /* best effort */ }
            Data = new AppData();
        }

        // Guard against nulls / bad values from hand-edited files.
        Data.Settings ??= new AppSettings();
        Data.Settings.Hotkey ??= Hotkey.Default;
        Data.Settings.AppRules ??= AppColorRule.Defaults();
        var s = Data.Settings;
        if (s.SettingsVersion < 2)
        {
            // v2 introduced automatic per-app color matching; switch existing installs to it.
            s.ColorMatch = ColorMatchMode.Auto;
        }
        if (s.SettingsVersion < 3)
        {
            // v3 split the shared view settings into separate History / Palettes settings.
            if (s.SwatchSize is int size) s.HistorySwatchSize = s.PaletteSwatchSize = size;
            if (s.ListView is bool list) s.HistoryListView = s.PaletteListView = list;
        }
        s.SwatchSize = null;
        s.ListView = null;
        s.SettingsVersion = AppSettings.CurrentSettingsVersion;
        Data.Settings.AppRules.RemoveAll(r => r == null || string.IsNullOrWhiteSpace(r.App));
        Data.History ??= new List<ColorEntry>();
        Data.Palettes ??= new List<Palette>();
        Data.History.RemoveAll(h => !IsHex(h.Hex));
        foreach (var p in Data.Palettes)
        {
            p.Colors ??= new List<string>();
            p.Colors.RemoveAll(c => !IsHex(c));
            p.Name ??= "Palette";
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(Folder);
        string tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(Data, JsonOptions));
        File.Move(tmp, FilePath, true);
    }

    private void Commit()
    {
        try { Save(); } catch (Exception) { /* disk errors shouldn't crash the picker */ }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SaveSettings(AppSettings settings)
    {
        Data.Settings = settings;
        TrimHistory();
        Commit();
    }

    private static bool IsHex(string? s) =>
        s is { Length: 6 } && s.All(Uri.IsHexDigit);

    // ---- History ---------------------------------------------------------

    public void AddToHistory(string hex)
    {
        hex = ColorUtil.Normalize(hex);
        // Picking the same color again moves it to the top instead of duplicating it.
        Data.History.RemoveAll(h => h.Hex == hex);
        Data.History.Insert(0, new ColorEntry { Hex = hex, PickedAt = DateTime.Now });
        TrimHistory();
        Commit();
    }

    private void TrimHistory()
    {
        int max = Math.Max(1, Data.Settings.MaxHistory);
        if (Data.History.Count > max) Data.History.RemoveRange(max, Data.History.Count - max);
    }

    public void RemoveFromHistory(string hex)
    {
        Data.History.RemoveAll(h => h.Hex == hex);
        Commit();
    }

    public void ClearHistory()
    {
        Data.History.Clear();
        Commit();
    }

    // ---- Palettes --------------------------------------------------------

    public Palette? FindPalette(string? id) => id == null ? null : Data.Palettes.FirstOrDefault(p => p.Id == id);

    public Palette CreatePalette(string? name = null, IEnumerable<string>? colors = null)
    {
        var palette = new Palette { Name = string.IsNullOrWhiteSpace(name) ? NextPaletteName() : name.Trim() };
        foreach (var c in colors ?? Enumerable.Empty<string>())
        {
            string hex = ColorUtil.Normalize(c);
            if (!palette.Colors.Contains(hex)) palette.Colors.Add(hex);
        }
        Data.Palettes.Add(palette);
        Commit();
        return palette;
    }

    private string NextPaletteName()
    {
        int n = Data.Palettes.Count + 1;
        while (Data.Palettes.Any(p => p.Name == $"Palette {n}")) n++;
        return $"Palette {n}";
    }

    public void RenamePalette(Palette palette, string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        palette.Name = name.Trim();
        Commit();
    }

    public void DeletePalette(Palette palette)
    {
        Data.Palettes.Remove(palette);
        Commit();
    }

    public void MovePalette(Palette palette, int delta)
    {
        int i = Data.Palettes.IndexOf(palette);
        int j = i + delta;
        if (i < 0 || j < 0 || j >= Data.Palettes.Count) return;
        Data.Palettes.RemoveAt(i);
        Data.Palettes.Insert(j, palette);
        Commit();
    }

    /// <summary>
    /// Puts a color into a palette at <paramref name="index"/> (or the end). If it is already
    /// in the palette it is moved there. If <paramref name="fromPalette"/> is a different palette
    /// and <paramref name="move"/> is true, the color is removed from that one.
    /// </summary>
    public void PlaceColor(Palette target, string hex, int index = -1, Palette? fromPalette = null, bool move = false)
    {
        hex = ColorUtil.Normalize(hex);
        int existing = target.Colors.IndexOf(hex);
        if (existing >= 0)
        {
            target.Colors.RemoveAt(existing);
            if (index > existing) index--;
        }
        if (index < 0 || index > target.Colors.Count) index = target.Colors.Count;
        target.Colors.Insert(index, hex);

        if (move && fromPalette != null && fromPalette != target)
            fromPalette.Colors.Remove(hex);

        Commit();
    }

    public void RemoveFromPalette(Palette palette, string hex)
    {
        palette.Colors.Remove(hex);
        Commit();
    }
}
