using System.Diagnostics;

namespace HexPicker;

/// <summary>
/// The visible top-level windows (front to back) and the app that owns each, captured at the same
/// moment as the eyedropper's screenshot, so we know which app any picked pixel came from.
/// </summary>
internal sealed class WindowSnapshot
{
    private readonly List<(Rectangle Bounds, string App)> _windows = new();

    public static WindowSnapshot Capture()
    {
        var snapshot = new WindowSnapshot();
        var names = new Dictionary<uint, string>();

        // EnumWindows lists top-level windows in z-order, topmost first.
        Native.EnumWindows((hwnd, _) =>
        {
            if (!Native.IsWindowVisible(hwnd) || Native.IsIconic(hwnd) || IsCloaked(hwnd)) return true;

            // Click-through overlays (game/GPU overlays, screen effects) aren't what the user sees as "the app".
            int exStyle = Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE);
            if ((exStyle & Native.WS_EX_TRANSPARENT) != 0) return true;

            var bounds = GetBounds(hwnd);
            if (bounds.Width <= 0 || bounds.Height <= 0) return true;

            Native.GetWindowThreadProcessId(hwnd, out uint pid);
            if (!names.TryGetValue(pid, out var name))
            {
                name = ProcessName(pid);
                names[pid] = name;
            }
            snapshot._windows.Add((bounds, name));
            return true;
        }, IntPtr.Zero);

        return snapshot;
    }

    /// <summary>Process name (e.g. "AfterFX") of the frontmost window at a screen point, or null.</summary>
    public string? AppAt(Point screenPoint)
    {
        foreach (var (bounds, app) in _windows)
            if (bounds.Contains(screenPoint)) return app;
        return null;
    }

    private static bool IsCloaked(IntPtr hwnd) =>
        Native.DwmGetWindowAttribute(hwnd, Native.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0;

    private static Rectangle GetBounds(IntPtr hwnd)
    {
        // Extended frame bounds exclude the invisible resize borders that GetWindowRect includes.
        if (Native.DwmGetWindowAttribute(hwnd, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out Native.RECT r,
                System.Runtime.InteropServices.Marshal.SizeOf<Native.RECT>()) != 0)
        {
            if (!Native.GetWindowRect(hwnd, out r)) return Rectangle.Empty;
        }
        return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
    }

    private static string ProcessName(uint pid)
    {
        try
        {
            using var p = Process.GetProcessById((int)pid);
            return p.ProcessName;
        }
        catch (Exception)
        {
            return "unknown";
        }
    }
}
