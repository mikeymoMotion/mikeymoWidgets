using Microsoft.Win32;

namespace HexPicker;

/// <summary>Adds/removes HexPicker from the current user's "Run" registry key.</summary>
internal static class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "HexPicker";

    private static string ExePath => Environment.ProcessPath ?? Application.ExecutablePath;

    public static void Apply(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey, true);
            if (enable)
                key.SetValue(ValueName, $"\"{ExePath}\" --minimized");
            else
                key.DeleteValue(ValueName, false);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Couldn't update the \"run on startup\" setting:\n\n" + ex.Message,
                "HexPicker", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
