# HexPicker

A small Windows system-tray app. Press a hotkey, click any pixel on any screen, and its hex code is copied to your clipboard. Every color you pick goes into a history. You can drag colors into palettes and export those palettes for your design apps.

## Features

- **Global hotkey eyedropper.** The default is **Ctrl + Alt + H**, and you can change it in Settings. It freezes every monitor and shows a magnifier loupe with the hex value under the cursor.
  - Click, Enter or Space picks the color.
  - Arrow keys move the cursor 1 px (hold Shift to move 10 px).
  - Esc or right-click cancels.
- **Copied instantly** as `#RRGGBB`. You can turn off the `#` and switch to lowercase in Settings.
- **History** of picked swatches with their hex codes. Click a swatch to copy it, or right-click it to copy RGB, add it to a palette, or remove it.
- **Size slider and Grid / List view**, separately for History and for Palettes (in each panel's header). Make swatches bigger or smaller, or switch to a list showing each color with its hex code and RGB values. Your choices are remembered.
- **Palettes (categories).** Drag swatches from History onto a palette.
  - Dropping a swatch onto empty space creates a new palette.
  - Dragging between palettes moves a color. Hold **Ctrl** to copy it instead.
  - Drag a swatch onto another one in the same palette to reorder.
  - Double-click a palette's name to rename it. The `•••` menu has move up/down, delete and copy all.
- **Export** one palette (its **Export ▾** button) or all of them (**Export all palettes** in the toolbar):

  | Format | Use it in |
  |---|---|
  | `.ase` Adobe Swatch Exchange | Illustrator, Photoshop, InDesign, Creative Cloud Libraries, Adobe Color, Affinity apps. Each palette becomes a named color group. |
  | `.aco` Photoshop Swatches | Photoshop (older versions too) |
  | `.jsx` After Effects script | Run it with **File > Scripts > Run Script File…**. For each palette it builds a comp of swatch solids and a null layer with one **Color Control** effect per color, ready to pick-whip into expressions. |
  | `.py` Cinema 4D script | Load it in **Extensions > Script Manager** and click **Execute**. It adds each palette as a swatch group in the document's color swatches. If swatches aren't available, it creates materials instead. |
  | `.gpl` | GIMP, Inkscape, Krita, Blender |
  | `.css` / `.json` / `.txt` | Code and anything else |

- **Match document colors.** Design apps shift colors when drawing them on screen, so a screen pixel can differ from the value in your project. For example, After Effects in its Rec.709 Gamma 2.4 working space shows #FD811D as #FD7A11. HexPicker can convert the screen value back:
  - **Automatic** (default): detects which app's window you picked from and uses that app's color space from a list you can edit in Settings. After Effects (`AfterFX`) is set to Rec.709 Gamma 2.4 out of the box. Apps not on the list copy the raw screen value. The loupe shows the detected app and conversion, e.g. `AfterFX · Rec.709 Gamma 2.4`.
  - **Rec.709 Gamma 2.4 / Gamma 2.2 / Off:** use one conversion for everything.
  - HexPicker can't read a project's working space directly, because After Effects doesn't expose it to other programs. If a project uses a different working space, change the After Effects rule.
  - Very dark values (below about 20/255) may be off by a step or two, because the screen has fewer distinct shades there.
- **Settings:** hotkey, run when Windows starts, `#` prefix, lowercase, pick notification, open window after picking, history size.
- Tray menu with **Recent colors** (click one to copy), Pick a color, Open, Settings and Exit.

Your data is stored in `%APPDATA%\HexPicker\hexpicker.json`.

## Download / build

**From GitHub Actions:** every push that touches `HexPicker/` builds a single self-contained `HexPicker.exe`, which needs no .NET install. Open the repo's **Actions** tab, then the latest *HexPicker build* run, and download the `HexPicker-win-x64` artifact.

**Locally** (needs the [.NET 8 SDK](https://dotnet.microsoft.com/download)):

```bash
dotnet run --project HexPicker
```

```bash
dotnet publish HexPicker/HexPicker.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

Put `HexPicker.exe` wherever you like (for example `%LOCALAPPDATA%\Programs\HexPicker`), run it, and turn on **Run HexPicker when Windows starts** in Settings. If you move the exe later, run it once from its new location and the startup entry updates itself.

## Notes

- The eyedropper captures what is actually on screen, so it works over any app, including video and other windows.
- Some combinations are reserved by Windows (many **Win + key** shortcuts, for example) or by other apps. If a hotkey can't be registered, Settings tells you, so you can pick another.
- Windows SmartScreen may warn the first time you run an unsigned exe. Click **More info > Run anyway**.
