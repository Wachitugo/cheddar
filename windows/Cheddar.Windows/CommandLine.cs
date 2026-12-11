using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Cheddar.Core;
using Cheddar.Core.Drivers;
using Cheddar.Core.Measurement;
using Cheddar.Core.Updates;

namespace Cheddar.Windows;

/// <summary>
/// Modo terminal integrado en <c>Cheddar.exe</c> (un solo exe para mantener el zip pequeño).
/// </summary>
/// <remarks>
/// <para><c>Cheddar.exe</c> es una app de ventanas (WinExe): Windows no le da consola. Por eso:</para>
/// <list type="bullet">
/// <item><c>--print</c>, <c>--list</c>, <c>--version</c>, <c>--help</c> se conectan a la consola de quien los lanzó
/// (<c>AttachConsole(ATTACH_PARENT_PROCESS)</c>); si no hay ninguna (doble clic, acceso directo), abren una propia.</item>
/// <item><c>--measure-dpi</c> y <c>--measure-polling</c> leen el teclado, así que siempre abren su propia ventana de
/// consola: compartir la de cmd haría que la terminal y Cheddar se disputen las teclas.</item>
/// </list>
/// <para>cmd no espera a las apps de ventanas: el prompt puede aparecer antes que la salida. Para evitarlo usa
/// <c>Cheddar.exe --print | more</c> (cmd) o <c>.\Cheddar.exe --print | Out-Host</c> (PowerShell), o <c>start /wait</c>.</para>
/// </remarks>
internal static class CommandLine
{
    private static readonly string[] Interactive = ["--measure-dpi", "--measure-polling"];
    private static bool _ownConsole;

    public static int Run(string[] args)
    {
        var arguments = args.Select(a => a.ToLowerInvariant()).ToList();
        AttachConsoleFor(interactive: arguments.Any(a => Interactive.Contains(a)));
        try
        {
            return Dispatch(args, arguments);
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"Error: {e.Message}");
            return 1;
        }
        finally
        {
            Console.Out.Flush();
            RestoreConsole();
            if (_ownConsole)
            {
                Console.Write("\nPress Enter to close…");
                Console.ReadLine();
            }
        }
    }

    private static int Dispatch(string[] args, List<string> arguments)
    {
        if (arguments.Contains("--help") || arguments.Contains("-h") || arguments.Contains("/?")) return Help();
        if (arguments.Contains("--version")) { Console.WriteLine($"Cheddar for Windows v{UpdateChecker.CurrentVersion} ({(UpdateChecker.CurrentDistribution == Distribution.Installer ? "installed" : "portable")}, {(UpdateChecker.IsArm64 ? "arm64" : "x64")})"); return 0; }
        if (arguments.Contains("--list")) return List();
        if (arguments.Contains("--print")) return Print();
        var dpiIndex = arguments.IndexOf("--measure-dpi");
        if (dpiIndex >= 0)
        {
            var cm = dpiIndex + 1 < args.Length && double.TryParse(args[dpiIndex + 1].Replace(',', '.'), NumberStyles.Float,
                CultureInfo.InvariantCulture, out var v) ? v : 10;
            return MeasureDpi(cm);
        }
        if (arguments.Contains("--measure-polling")) return MeasurePolling();
        Console.Error.WriteLine($"Unknown option: {string.Join(' ', args)}");
        Help();
        return 2;
    }

    private static int Help()
    {
        Console.WriteLine($"""
            Cheddar for Windows v{UpdateChecker.CurrentVersion} (beta) - terminal mode

            Usage: Cheddar.exe [option]
              (no option)          Open the app in the system tray
              --print              Read the battery of every supported mouse
              --list               List every connected HID collection (to report new mice)
              --measure-dpi [cm]   Measure DPI by sliding the mouse [cm] (default 10); opens its own window
              --measure-polling    Measure the polling rate (move the mouse in circles for 3 s); opens its own window
              --version            Show the version
              --help               Show this help

            Tip: to make the terminal wait for the output use
              cmd:         Cheddar.exe --print | more
              PowerShell:  .\Cheddar.exe --print | Out-Host

            More information: https://github.com/Wachitugo/cheddar
            """);
        return 0;
    }

    private static int List()
    {
        Console.WriteLine($"{"VID:PID",-10} {"Page:Usage",-11} {"In/Out/Feat",-12} {"IDs",-5} {"Transport",-13} {"Driver",-24} Product");
        foreach (var info in DeviceManager.AllDevices())
        {
            var driver = DriverRegistry.DriverFor(info, includeExperimental: true);
            var page = $"{info.UsagePage:X4}:{info.Usage:X4}";
            var sizes = $"{info.MaxInputReportSize}/{info.MaxOutputReportSize}/{info.MaxFeatureReportSize}";
            var ids = $"{(info.InputUsesReportIds ? "I" : "-")}{(info.OutputUsesReportIds ? "O" : "-")}{(info.FeatureUsesReportIds ? "F" : "-")}";
            var name = string.IsNullOrEmpty(info.Product) ? "(unnamed)" : info.Product;
            Console.WriteLine($"{info.VidPid,-10} {page,-11} {sizes,-12} {ids,-5} {info.Transport,-13} {driver?.Id ?? "-",-24} {name}");
        }
        Console.WriteLine();
        Console.WriteLine("Sizes in bytes, including the Windows report ID byte. IDs: I/O/F = the report uses IDs.");
        return 0;
    }

    private static int Print()
    {
        var manager = new DeviceManager(includeExperimental: true);
        var mice = manager.Detect();
        if (mice.Count == 0)
        {
            Console.WriteLine("No supported mouse found. Run --list and report it on GitHub.");
            return 1;
        }
        foreach (var mouse in mice)
        {
            var started = DateTime.Now;
            BatteryReading? reading;
            try { reading = mouse.Read(); }
            catch (Exception e) { Console.WriteLine($"[{mouse.Status.Title()}] {mouse.Name} ({mouse.Brand}, {mouse.Identifier}): error {e.Message}"); continue; }
            var elapsed = (DateTime.Now - started).TotalSeconds;
            var text = reading is null
                ? "no reading (mouse asleep or off?)"
                : $"{reading.Percent}%{(reading.Charging == true ? " (charging)" : "")}{(reading.DeviceName is { } n ? $" - {n}" : "")}";
            Console.WriteLine($"[{mouse.Status.Title()}] {mouse.Name} ({mouse.Brand}, {mouse.Identifier}, driver {mouse.DriverId}): {text}  [{elapsed:0.00} s]");
        }
        return 0;
    }

    private static int MeasureDpi(double centimeters)
    {
        if (centimeters <= 0) { Console.WriteLine("The distance must be greater than 0."); return 2; }
        Console.Write("Place a ruler next to the mouse. Press Enter to start...");
        Console.ReadLine();
        using var monitor = new RawMouseMonitor();
        monitor.Start();
        Console.Write($"Measuring: slide the mouse {centimeters.ToString(System.Globalization.CultureInfo.InvariantCulture)} cm in a straight line and press Enter...");
        Console.ReadLine();
        var (x, y) = monitor.Sums();
        monitor.Stop();
        Console.WriteLine($"Counts: X = {x}, Y = {y}");
        if (DpiMath.Dpi(DpiMath.DominantCounts(x, y), centimeters, DistanceUnit.Centimeters) is not { } dpi)
        {
            Console.WriteLine("No movement was recorded.");
            return 1;
        }
        Console.WriteLine($"DPI ~ {DpiMath.Rounded(dpi)} (exact: {dpi.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)})");
        return 0;
    }

    private static int MeasurePolling()
    {
        Console.Write("Press Enter and move the mouse in circles for 3 seconds...");
        Console.ReadLine();
        using var monitor = new RawMouseMonitor();
        monitor.Start();
        Thread.Sleep(3000);
        var times = monitor.Timestamps();
        monitor.Stop();
        if (PollingMath.Analyze(times) is not { } result)
        {
            Console.WriteLine("Not enough movement was received.");
            return 1;
        }
        Console.WriteLine($"Polling ~ {result.Nearest} Hz (average {result.Average:0} Hz, peak {result.Peak:0} Hz, {result.Samples} reports)");
        return 0;
    }

    // ---- Consola ----

    private static void AttachConsoleFor(bool interactive)
    {
        Encoding encoding;
        if (IsRedirected(STD_OUTPUT_HANDLE))
        {
            // `| more`, `| Out-Host`, `> archivo`: se escribe en la tubería con la página de códigos de la consola
            // de quien nos lanzó, que es la que usan more/PowerShell para decodificar. Sin consola padre, UTF-8.
            encoding = new UTF8Encoding(false);
            if (AttachConsole(ATTACH_PARENT_PROCESS))
            {
                var codePage = GetConsoleOutputCP();
                FreeConsole();
                encoding = EncodingFor(codePage) ?? encoding;
            }
        }
        else
        {
            if (interactive || !AttachConsole(ATTACH_PARENT_PROCESS))
            {
                AllocConsole();
                _ownConsole = true;
            }
            else
            {
                Console.WriteLine(); // la salida empieza en una línea nueva, después del prompt
            }
            // UTF-8 en la consola; la página original se restaura al salir para no cambiarle la consola al usuario.
            _originalCodePage = GetConsoleOutputCP();
            SetConsoleOutputCP(65001);
            encoding = new UTF8Encoding(false);
        }
        // Reabrir los flujos estándar con los handles actuales (los de una app de ventanas están vacíos al arrancar).
        Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), encoding) { AutoFlush = true });
        Console.SetError(new StreamWriter(Console.OpenStandardError(), encoding) { AutoFlush = true });
        Console.SetIn(new StreamReader(Console.OpenStandardInput()));
    }

    private static uint _originalCodePage;

    private static void RestoreConsole()
    {
        if (_originalCodePage != 0 && !_ownConsole) SetConsoleOutputCP(_originalCodePage);
    }

    private static Encoding? EncodingFor(uint codePage)
    {
        if (codePage is 0 or 65001) return null;
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding((int)codePage);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary><c>true</c> si la salida ya va a un archivo o tubería (p. ej. <c>| more</c>): entonces no hace falta consola.</summary>
    private static bool IsRedirected(int stdHandle)
    {
        var handle = GetStdHandle(stdHandle);
        if (handle == IntPtr.Zero || handle == new IntPtr(-1)) return false;
        var type = GetFileType(handle);
        return type is FILE_TYPE_DISK or FILE_TYPE_PIPE;
    }

    private const int ATTACH_PARENT_PROCESS = -1;
    private const int STD_OUTPUT_HANDLE = -11;
    private const uint FILE_TYPE_DISK = 0x0001, FILE_TYPE_PIPE = 0x0003;

    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool AttachConsole(int processId);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool AllocConsole();
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool FreeConsole();
    [DllImport("kernel32.dll")] private static extern uint GetConsoleOutputCP();
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetConsoleOutputCP(uint codePage);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr GetStdHandle(int handle);
    [DllImport("kernel32.dll")] private static extern uint GetFileType(IntPtr handle);
}
