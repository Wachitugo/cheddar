namespace Cheddar.Windows;

internal static class Program
{
    private const string RestartVariable = "CHEDDAR_RESTARTING";

    /// <summary>Starts a new instance and quits this one (used to apply a new UI language).</summary>
    public static void Restart()
    {
        if (Environment.ProcessPath is not { } path) return;
        var start = new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = false };
        start.Environment[RestartVariable] = "1";
        System.Diagnostics.Process.Start(start);
        // ExitThread removes the tray icon; the new instance waits for this one's mutex.
        if (TrayApp.Current is { } app) app.ExitThread(); else Application.Exit();
    }

    [STAThread]
    private static int Main(string[] args)
    {
        // Con argumentos (--print, --list, --measure-dpi…) funciona como herramienta de terminal.
        if (args.Length > 0) return CommandLine.Run(args);

        var settings = AppSettings.Load();
        L.Apply(settings.Language);

        using var mutex = new Mutex(true, @"Local\io.github.wachitugo.cheddar", out var first);
        // After "Restart Cheddar" the previous instance may still be closing: wait for it briefly.
        if (!first && Environment.GetEnvironmentVariable(RestartVariable) == "1")
        {
            try { first = mutex.WaitOne(TimeSpan.FromSeconds(10)); }
            catch (AbandonedMutexException) { first = true; }
        }
        if (!first)
        {
            MessageBox.Show(L.T("Cheddar is already running: look for it in the system tray, next to the clock (it may be under the ^ arrow)."),
                "Cheddar", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 0;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApp());
        return 0;
    }
}
