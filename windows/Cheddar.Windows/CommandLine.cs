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
            if (_ownConsole)
            {
                Console.Write("\nPulsa Enter para cerrar…");
                Console.ReadLine();
            }
        }
    }

    private static int Dispatch(string[] args, List<string> arguments)
    {
        if (arguments.Contains("--help") || arguments.Contains("-h") || arguments.Contains("/?")) return Help();
        if (arguments.Contains("--version")) { Console.WriteLine($"Cheddar para Windows v{UpdateChecker.CurrentVersion}"); return 0; }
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
        Console.Error.WriteLine($"Opción desconocida: {string.Join(' ', args)}");
        Help();
        return 2;
    }

    private static int Help()
    {
        Console.WriteLine($"""
            Cheddar para Windows v{UpdateChecker.CurrentVersion} (beta) — modo terminal

            Uso: Cheddar.exe [opción]
              (sin opción)         Abre la app en la bandeja del sistema
              --print              Lee la batería de todos los mouses compatibles
              --list               Lista todas las colecciones HID conectadas (para reportar mouses nuevos)
              --measure-dpi [cm]   Mide el DPI deslizando el mouse [cm] (10 por defecto); abre su propia ventana
              --measure-polling    Mide el polling rate (mueve el mouse en círculos 3 s); abre su propia ventana
              --version            Muestra la versión
              --help               Muestra esta ayuda

            Consejo: para que la terminal espere la salida usa
              cmd:         Cheddar.exe --print | more
              PowerShell:  .\Cheddar.exe --print | Out-Host

            Más información: https://github.com/Wachitugo/cheddar
            """);
        return 0;
    }

    private static int List()
    {
        Console.WriteLine($"{"VID:PID",-10} {"Página:Uso",-11} {"In/Out/Feat",-12} {"IDs",-5} {"Transporte",-13} {"Driver",-24} Producto");
        foreach (var info in DeviceManager.AllDevices())
        {
            var driver = DriverRegistry.DriverFor(info, includeExperimental: true);
            var page = $"{info.UsagePage:X4}:{info.Usage:X4}";
            var sizes = $"{info.MaxInputReportSize}/{info.MaxOutputReportSize}/{info.MaxFeatureReportSize}";
            var ids = $"{(info.InputUsesReportIds ? "I" : "-")}{(info.OutputUsesReportIds ? "O" : "-")}{(info.FeatureUsesReportIds ? "F" : "-")}";
            var name = string.IsNullOrEmpty(info.Product) ? "(sin nombre)" : info.Product;
            Console.WriteLine($"{info.VidPid,-10} {page,-11} {sizes,-12} {ids,-5} {info.Transport,-13} {driver?.Id ?? "-",-24} {name}");
        }
        Console.WriteLine();
        Console.WriteLine("Tamaños en bytes incluyendo el byte de report ID de Windows. IDs: I/O/F = el report usa IDs.");
        return 0;
    }

    private static int Print()
    {
        var manager = new DeviceManager(includeExperimental: true);
        var mice = manager.Detect();
        if (mice.Count == 0)
        {
            Console.WriteLine("No se encontró ningún mouse compatible. Ejecuta --list y repórtalo en GitHub.");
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
                ? "sin lectura (¿mouse dormido o apagado?)"
                : $"{reading.Percent}%{(reading.Charging == true ? " (cargando)" : "")}{(reading.DeviceName is { } n ? $" — {n}" : "")}";
            Console.WriteLine($"[{mouse.Status.Title()}] {mouse.Name} ({mouse.Brand}, {mouse.Identifier}, driver {mouse.DriverId}): {text}  [{elapsed:0.00} s]");
        }
        return 0;
    }

    private static int MeasureDpi(double centimeters)
    {
        if (centimeters <= 0) { Console.WriteLine("La distancia debe ser mayor que 0."); return 2; }
        Console.Write("Pon una regla junto al mouse. Pulsa Enter para empezar…");
        Console.ReadLine();
        using var monitor = new RawMouseMonitor();
        monitor.Start();
        Console.Write($"Midiendo: desliza el mouse {centimeters} cm en línea recta y pulsa Enter…");
        Console.ReadLine();
        var (x, y) = monitor.Sums();
        monitor.Stop();
        Console.WriteLine($"Cuentas: X = {x}, Y = {y}");
        if (DpiMath.Dpi(DpiMath.DominantCounts(x, y), centimeters, DistanceUnit.Centimeters) is not { } dpi)
        {
            Console.WriteLine("No se registró movimiento.");
            return 1;
        }
        Console.WriteLine($"DPI ≈ {DpiMath.Rounded(dpi)} (exacto: {dpi:0.0})");
        return 0;
    }

    private static int MeasurePolling()
    {
        Console.Write("Pulsa Enter y mueve el mouse en círculos durante 3 segundos…");
        Console.ReadLine();
        using var monitor = new RawMouseMonitor();
        monitor.Start();
        Thread.Sleep(3000);
        var times = monitor.Timestamps();
        monitor.Stop();
        if (PollingMath.Analyze(times) is not { } result)
        {
            Console.WriteLine("No se recibió suficiente movimiento.");
            return 1;
        }
        Console.WriteLine($"Polling ≈ {result.Nearest} Hz (promedio {result.Average:0} Hz, pico {result.Peak:0} Hz, {result.Samples} reports)");
        return 0;
    }

    // ---- Consola ----

    private static void AttachConsoleFor(bool interactive)
    {
        var redirected = IsRedirected(STD_OUTPUT_HANDLE);
        if (!redirected)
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
        }
        // Reabrir los flujos estándar con los handles actuales (los de una app de ventanas están vacíos al arrancar).
        var utf8 = new UTF8Encoding(false);
        Console.OutputEncoding = utf8;
        Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush = true });
        Console.SetError(new StreamWriter(Console.OpenStandardError(), utf8) { AutoFlush = true });
        Console.SetIn(new StreamReader(Console.OpenStandardInput()));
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
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr GetStdHandle(int handle);
    [DllImport("kernel32.dll")] private static extern uint GetFileType(IntPtr handle);
}
