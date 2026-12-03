using System.Text;
using System.Text.Json;

namespace HexPicker;

internal enum PaletteFormat
{
    Ase,
    Aco,
    Gpl,
    AfterEffects,
    Cinema4D,
    Css,
    Json,
    Text,
}

internal sealed record FormatInfo(PaletteFormat Format, string Label, string Extension, string Filter);

/// <summary>Writes palettes to swatch / palette files for design apps.</summary>
internal static class PaletteExporter
{
    public static readonly FormatInfo[] Formats =
    {
        new(PaletteFormat.Ase, "Adobe Swatch Exchange (.ase) — Illustrator, Photoshop, InDesign, CC Libraries, Affinity", "ase",
            "Adobe Swatch Exchange (*.ase)|*.ase"),
        new(PaletteFormat.Aco, "Photoshop Swatches (.aco)", "aco",
            "Photoshop Swatches (*.aco)|*.aco"),
        new(PaletteFormat.AfterEffects, "After Effects script (.jsx) — builds swatch comps + Color Controls", "jsx",
            "After Effects script (*.jsx)|*.jsx"),
        new(PaletteFormat.Cinema4D, "Cinema 4D script (.py) — adds color swatch groups", "py",
            "Cinema 4D Python script (*.py)|*.py"),
        new(PaletteFormat.Gpl, "GIMP / Inkscape / Krita / Blender palette (.gpl)", "gpl",
            "GIMP palette (*.gpl)|*.gpl"),
        new(PaletteFormat.Css, "CSS variables (.css)", "css", "CSS (*.css)|*.css"),
        new(PaletteFormat.Json, "JSON (.json)", "json", "JSON (*.json)|*.json"),
        new(PaletteFormat.Text, "Plain hex list (.txt)", "txt", "Text (*.txt)|*.txt"),
    };

    public static void Export(string path, PaletteFormat format, IReadOnlyList<Palette> palettes)
    {
        switch (format)
        {
            case PaletteFormat.Ase: File.WriteAllBytes(path, WriteAse(palettes)); break;
            case PaletteFormat.Aco: File.WriteAllBytes(path, WriteAco(palettes)); break;
            case PaletteFormat.Gpl: WriteText(path, WriteGpl(palettes)); break;
            case PaletteFormat.AfterEffects: WriteText(path, WriteAfterEffects(palettes)); break;
            case PaletteFormat.Cinema4D: WriteText(path, WriteCinema4D(palettes)); break;
            case PaletteFormat.Css: WriteText(path, WriteCss(palettes)); break;
            case PaletteFormat.Json: WriteText(path, WriteJson(palettes)); break;
            case PaletteFormat.Text: WriteText(path, WriteTextList(palettes)); break;
            default: throw new ArgumentOutOfRangeException(nameof(format));
        }
    }

    private static void WriteText(string path, string content) =>
        File.WriteAllText(path, content, new UTF8Encoding(false));

    // ---- Adobe Swatch Exchange ------------------------------------------
    // Big-endian. Header "ASEF", version 1.0, block count, then blocks:
    // group start (0xC001), color entry (0x0001), group end (0xC002).

    public static byte[] WriteAse(IReadOnlyList<Palette> palettes)
    {
        var blocks = new List<(ushort Type, byte[] Body)>();
        foreach (var p in palettes)
        {
            blocks.Add((0xC001, AseString(p.Name)));
            foreach (var hex in p.Colors)
            {
                var c = ColorUtil.FromHex(hex);
                var body = new MemoryStream();
                body.Write(AseString("#" + hex));
                body.Write(Encoding.ASCII.GetBytes("RGB "));
                WriteF32(body, c.R / 255f);
                WriteF32(body, c.G / 255f);
                WriteF32(body, c.B / 255f);
                WriteU16(body, 2); // 0 = global, 1 = spot, 2 = normal
                blocks.Add((0x0001, body.ToArray()));
            }
            blocks.Add((0xC002, Array.Empty<byte>()));
        }

        var ms = new MemoryStream();
        ms.Write(Encoding.ASCII.GetBytes("ASEF"));
        WriteU16(ms, 1);
        WriteU16(ms, 0);
        WriteU32(ms, (uint)blocks.Count);
        foreach (var (type, body) in blocks)
        {
            WriteU16(ms, type);
            WriteU32(ms, (uint)body.Length);
            ms.Write(body);
        }
        return ms.ToArray();
    }

    private static byte[] AseString(string s)
    {
        var ms = new MemoryStream();
        WriteU16(ms, (ushort)(s.Length + 1)); // length in UTF-16 units, including terminator
        ms.Write(Encoding.BigEndianUnicode.GetBytes(s));
        WriteU16(ms, 0);
        return ms.ToArray();
    }

    // ---- Photoshop .aco ---------------------------------------------------
    // Version 1 section (no names) followed by version 2 section (with names).

    public static byte[] WriteAco(IReadOnlyList<Palette> palettes)
    {
        var colors = palettes.SelectMany(p => p.Colors.Select(h => (Palette: p.Name, Hex: h))).ToList();
        bool multi = palettes.Count > 1;
        var ms = new MemoryStream();
        for (ushort version = 1; version <= 2; version++)
        {
            WriteU16(ms, version);
            WriteU16(ms, (ushort)colors.Count);
            foreach (var (paletteName, hex) in colors)
            {
                var c = ColorUtil.FromHex(hex);
                WriteU16(ms, 0); // RGB color space
                WriteU16(ms, (ushort)(c.R * 257));
                WriteU16(ms, (ushort)(c.G * 257));
                WriteU16(ms, (ushort)(c.B * 257));
                WriteU16(ms, 0);
                if (version == 2)
                {
                    string name = multi ? $"{paletteName} #{hex}" : "#" + hex;
                    WriteU32(ms, (uint)(name.Length + 1));
                    ms.Write(Encoding.BigEndianUnicode.GetBytes(name));
                    WriteU16(ms, 0);
                }
            }
        }
        return ms.ToArray();
    }

    // ---- GIMP .gpl -------------------------------------------------------

    public static string WriteGpl(IReadOnlyList<Palette> palettes)
    {
        var sb = new StringBuilder();
        sb.Append("GIMP Palette\n");
        sb.Append("Name: ").Append(palettes.Count == 1 ? palettes[0].Name : "HexPicker Palettes").Append('\n');
        sb.Append("Columns: 8\n#\n");
        foreach (var p in palettes)
        {
            if (palettes.Count > 1) sb.Append("# ").Append(p.Name).Append('\n');
            foreach (var hex in p.Colors)
            {
                var c = ColorUtil.FromHex(hex);
                string name = palettes.Count > 1 ? $"{p.Name} #{hex}" : "#" + hex;
                sb.Append($"{c.R,3} {c.G,3} {c.B,3}\t{name}\n");
            }
        }
        return sb.ToString();
    }

    // ---- After Effects ExtendScript -------------------------------------

    public static string WriteAfterEffects(IReadOnlyList<Palette> palettes)
    {
        var sb = new StringBuilder();
        sb.Append("// HexPicker palette export for Adobe After Effects\n");
        sb.Append("// In After Effects: File > Scripts > Run Script File... and choose this file.\n");
        sb.Append("// For each palette it creates a comp of swatch solids plus a null layer with\n");
        sb.Append("// one Color Control effect per color, ready to pick-whip into expressions.\n\n");
        sb.Append("(function () {\n");
        sb.Append("    var palettes = ").Append(PalettesAsJsArray(palettes)).Append(";\n\n");
        sb.Append("""
    function hexToRgb(h) {
        return [parseInt(h.substr(0, 2), 16) / 255, parseInt(h.substr(2, 2), 16) / 255, parseInt(h.substr(4, 2), 16) / 255];
    }

    if (!app.project) { app.newProject(); }
    app.beginUndoGroup("HexPicker Palette Import");
    var size = 100, cols = 8, made = 0;
    var folder = app.project.items.addFolder("HexPicker Palettes");
    for (var p = 0; p < palettes.length; p++) {
        var pal = palettes[p];
        var n = pal.colors.length;
        if (n === 0) { continue; }
        var w = Math.min(n, cols) * size;
        var h = Math.ceil(n / cols) * size;
        var comp = app.project.items.addComp("Palette - " + pal.name, w, h, 1, 10, 30);
        comp.parentFolder = folder;
        var controls = comp.layers.addNull();
        controls.name = pal.name + " Colors";
        controls.enabled = false;
        for (var i = 0; i < n; i++) {
            var hex = pal.colors[i];
            var rgb = hexToRgb(hex);
            var fx = controls.property("ADBE Effect Parade").addProperty("ADBE Color Control");
            fx.name = "#" + hex;
            fx.property(1).setValue(rgb);
            var solid = comp.layers.addSolid(rgb, "#" + hex, size, size, 1, 10);
            solid.property("ADBE Transform Group").property("ADBE Position")
                 .setValue([(i % cols) * size + size / 2, Math.floor(i / cols) * size + size / 2]);
            solid.source.parentFolder = folder;
        }
        controls.moveToBeginning();
        made++;
    }
    app.endUndoGroup();
    alert("HexPicker: created " + made + " palette comp(s) in the \"HexPicker Palettes\" folder.");

""");
        sb.Append("})();\n");
        return sb.ToString();
    }

    // ---- Cinema 4D Python -----------------------------------------------

    public static string WriteCinema4D(IReadOnlyList<Palette> palettes)
    {
        var sb = new StringBuilder();
        sb.Append("\"\"\"HexPicker palette export for Maxon Cinema 4D (R21 or newer).\n\n");
        sb.Append("In Cinema 4D: Extensions > Script Manager, File > Load Script... choose this file, then Execute.\n");
        sb.Append("Each palette is added as a color swatch group to the active document (visible in any\n");
        sb.Append("color picker's Swatches section). If swatches aren't available, or CREATE_MATERIALS is\n");
        sb.Append("True, a standard material is created for every color instead / as well.\n\"\"\"\n");
        sb.Append("import c4d\n\n");
        sb.Append("CREATE_MATERIALS = False\n\n");
        sb.Append("PALETTES = ").Append(PalettesAsPyList(palettes)).Append("\n\n");
        sb.Append("""
def hex_to_vector(h):
    return c4d.Vector(int(h[0:2], 16) / 255.0, int(h[2:4], 16) / 255.0, int(h[4:6], 16) / 255.0)


def add_swatches(doc):
    from c4d.modules import colorchooser
    data = colorchooser.ColorSwatchData(doc)
    for name, colors in PALETTES:
        group = data.AddGroup(c4d.SWATCH_CATEGORY_DOCUMENT, name)
        for h in colors:
            group.AddColor(hex_to_vector(h))
        index = data.GetGroupCount(c4d.SWATCH_CATEGORY_DOCUMENT) - 1
        data.SetGroupAtIndex(index, group)
    data.Save(doc)


def add_materials(doc):
    for name, colors in PALETTES:
        for h in colors:
            mat = c4d.BaseMaterial(c4d.Mmaterial)
            mat.SetName("%s #%s" % (name, h))
            mat[c4d.MATERIAL_COLOR_COLOR] = hex_to_vector(h)
            doc.InsertMaterial(mat)


def main():
    doc = c4d.documents.GetActiveDocument()
    doc.StartUndo()
    swatches_ok = True
    try:
        add_swatches(doc)
    except Exception as e:
        swatches_ok = False
        print("HexPicker: couldn't add swatches (%s); creating materials instead." % e)
    if CREATE_MATERIALS or not swatches_ok:
        add_materials(doc)
    doc.EndUndo()
    c4d.EventAdd()
    count = sum(len(c) for _, c in PALETTES)
    where = "swatch groups" if swatches_ok else "materials"
    c4d.gui.MessageDialog("HexPicker: imported %d colors as %s." % (count, where))


if __name__ == "__main__":
    main()

""");
        return sb.ToString();
    }

    // ---- CSS / JSON / text ----------------------------------------------

    public static string WriteCss(IReadOnlyList<Palette> palettes)
    {
        var sb = new StringBuilder("/* HexPicker palette export */\n:root {\n");
        foreach (var p in palettes)
        {
            string slug = Slug(p.Name);
            sb.Append($"  /* {p.Name.Replace("*/", "* /")} */\n");
            for (int i = 0; i < p.Colors.Count; i++)
                sb.Append($"  --{slug}-{i + 1}: #{p.Colors[i]};\n");
        }
        sb.Append("}\n");
        return sb.ToString();
    }

    public static string WriteJson(IReadOnlyList<Palette> palettes)
    {
        var data = palettes.Select(p => new
        {
            name = p.Name,
            colors = p.Colors.Select(h =>
            {
                var c = ColorUtil.FromHex(h);
                return new { hex = "#" + h, rgb = new[] { (int)c.R, c.G, c.B } };
            }),
        });
        return JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }) + "\n";
    }

    public static string WriteTextList(IReadOnlyList<Palette> palettes)
    {
        var sb = new StringBuilder();
        foreach (var p in palettes)
        {
            if (palettes.Count > 1) sb.Append("# ").Append(p.Name).Append('\n');
            foreach (var hex in p.Colors) sb.Append('#').Append(hex).Append('\n');
            if (palettes.Count > 1) sb.Append('\n');
        }
        return sb.ToString();
    }

    // ---- Helpers ---------------------------------------------------------

    private static string Slug(string name)
    {
        var sb = new StringBuilder();
        foreach (char ch in name.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch) && ch < 128) sb.Append(ch);
            else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
        }
        string slug = sb.ToString().Trim('-');
        return slug.Length == 0 ? "color" : char.IsDigit(slug[0]) ? "c-" + slug : slug;
    }

    /// <summary>Double-quoted string literal valid in both JavaScript and Python.</summary>
    private static string Quote(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (char ch in s)
        {
            switch (ch)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"': sb.Append("\\\""); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (ch < 0x20 || ch > 0x7E) sb.Append($"\\u{(int)ch:x4}");
                    else sb.Append(ch);
                    break;
            }
        }
        return sb.Append('"').ToString();
    }

    private static string PalettesAsJsArray(IReadOnlyList<Palette> palettes)
    {
        var items = palettes.Select(p =>
            $"\n        {{ name: {Quote(p.Name)}, colors: [{string.Join(", ", p.Colors.Select(Quote))}] }}");
        return "[" + string.Join(",", items) + "\n    ]";
    }

    private static string PalettesAsPyList(IReadOnlyList<Palette> palettes)
    {
        var items = palettes.Select(p =>
            $"\n    ({Quote(p.Name)}, [{string.Join(", ", p.Colors.Select(Quote))}])");
        return "[" + string.Join(",", items) + "\n]";
    }

    private static void WriteU16(Stream s, ushort v)
    {
        s.WriteByte((byte)(v >> 8));
        s.WriteByte((byte)v);
    }

    private static void WriteU32(Stream s, uint v)
    {
        s.WriteByte((byte)(v >> 24));
        s.WriteByte((byte)(v >> 16));
        s.WriteByte((byte)(v >> 8));
        s.WriteByte((byte)v);
    }

    private static void WriteF32(Stream s, float v) => WriteU32(s, BitConverter.SingleToUInt32Bits(v));
}
