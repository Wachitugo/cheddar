using System.Globalization;
using Cheddar.Core;
using Cheddar.Core.Drivers;
using Cheddar.Core.Measurement;
using Cheddar.Core.Updates;

// cheddar-cli.exe: modo terminal de Cheddar para Windows (diagnóstico y reportes de dispositivos).
// Es un exe de consola aparte porque Cheddar.exe es una app de bandeja (WinExe) y su salida no se ve en la terminal.

Console.OutputEncoding = System.Text.Encoding.UTF8;
var arguments = args.Select(a => a.ToLowerInvariant()).ToList();

if (arguments.Count == 0 || arguments.Contains("--help") || arguments.Contains("-h") || arguments.Contains("/?"))
    return Help();
if (arguments.Contains("--version")) { Console.WriteLine($"Cheddar para Windows v{UpdateChecker.CurrentVersion}"); return 0; }
if (arguments.Contains("--list")) return List();
if (arguments.Contains("--print")) return Print();
var dpiIndex = arguments.IndexOf("--measure-dpi");
if (dpiIndex >= 0)
{
    var cm = dpiIndex + 1 < args.Length && double.TryParse(args[dpiIndex + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 10;
    return MeasureDpi(cm);
}
if (arguments.Contains("--measure-polling")) return MeasurePolling();
Console.Error.WriteLine($"Opción desconocida: {string.Join(' ', args)}");
return Help(2);

static int Help(int code = 0)
{
    Console.WriteLine($"""
        Cheddar para Windows v{UpdateChecker.CurrentVersion} (beta) — modo terminal

        Uso: cheddar-cli.exe <opción>
          --print              Lee la batería de todos los mouses compatibles
          --list               Lista todas las colecciones HID conectadas (para reportar mouses nuevos)
          --measure-dpi [cm]   Mide el DPI: Enter para empezar, desliza el mouse [cm] (10 por defecto)
                               en línea recta y Enter para terminar
          --measure-polling    Mide el polling rate (mueve el mouse en círculos 3 s)
          --version            Muestra la versión
          --help               Muestra esta ayuda

        La app de bandeja es Cheddar.exe. Más información: https://github.com/Wachitugo/cheddar
        """);
    return code;
}

static int List()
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

static int Print()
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

static int MeasureDpi(double centimeters)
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

static int MeasurePolling()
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
