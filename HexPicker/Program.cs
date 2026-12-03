namespace HexPicker;

internal static class Program
{
    private const string MutexName = "HexPicker.SingleInstance.7F3A";
    internal const string ShowEventName = "HexPicker.ShowWindow.7F3A";

    [STAThread]
    private static void Main(string[] args)
    {
        using var mutex = new Mutex(true, MutexName, out bool isFirstInstance);
        if (!isFirstInstance)
        {
            // Already running: ask the existing instance to show its window, then quit.
            try
            {
                using var showEvent = EventWaitHandle.OpenExisting(ShowEventName);
                showEvent.Set();
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                // The other instance is still starting up; nothing to do.
            }
            return;
        }

        bool startMinimized = args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => LogCrash(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => LogCrash(e.ExceptionObject as Exception);

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new TrayContext(startMinimized));
    }

    private static void LogCrash(Exception? ex)
    {
        string logPath = Path.Combine(DataStore.Folder, "error.log");
        try
        {
            Directory.CreateDirectory(DataStore.Folder);
            File.AppendAllText(logPath, $"[{DateTime.Now:u}] Unhandled error{Environment.NewLine}{ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch { /* best effort */ }
        MessageBox.Show($"Something went wrong:\n\n{ex?.Message}\n\nDetails were saved to:\n{logPath}",
            "HexPicker", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
