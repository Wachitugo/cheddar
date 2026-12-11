namespace Cheddar.Windows;

internal static class Program
{
    private const string RestartVariable = "CHEDDAR_RESTARTING";
    public const string BackgroundArgument = "--background";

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
        Cheddar.Core.Updates.UpdateChecker.CurrentDistribution = InstallInfo.Distribution;

        // Con argumentos (--print, --list, --measure-dpi…) funciona como herramienta de terminal.
        // "--background" (Start with Windows) is not a terminal command: it starts the tray app.
        var background = args.Any(a => string.Equals(a, BackgroundArgument, StringComparison.OrdinalIgnoreCase));
        if (args.Length > 0 && !background) return CommandLine.Run(args);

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

/// <summary>Whether this copy was installed with Cheddar-Setup.exe (which writes <c>HKCU\Software\Cheddar\InstallDir</c>).</summary>
internal static class InstallInfo
{
    public static string? InstallDir
    {
        get
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Cheddar");
                return key?.GetValue("InstallDir") as string;
            }
            catch { return null; }
        }
    }

    public static Cheddar.Core.Updates.Distribution Distribution =>
        Cheddar.Core.Updates.ReleaseAssets.Detect(Environment.ProcessPath, InstallDir);
}
