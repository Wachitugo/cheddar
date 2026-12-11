namespace Cheddar.Core;

/// <summary>Nivel de confianza de un driver (igual que en la app de macOS).</summary>
public enum DriverStatus
{
    /// <summary>Probado en hardware real (en macOS; en Windows la beta aún no se ha probado).</summary>
    Verified,
    /// <summary>Implementado desde documentación de terceros, sin probar en hardware por el proyecto.</summary>
    Experimental,
}

public static class DriverStatusExtensions
{
    public static string Title(this DriverStatus status) => status == DriverStatus.Verified ? "Verified" : "Experimental";
}

/// <summary>Tipo de dispositivo (ícono, textos y agrupación en Dispositivos). Igual que <c>DeviceKind</c> de macOS.</summary>
public enum DeviceKind { Mouse, Keyboard, Other }

public static class DeviceKinds
{
    /// <summary>Etiqueta fija en inglés para el CLI.</summary>
    public static string CliTitle(this DeviceKind kind) => kind switch
    {
        DeviceKind.Keyboard => "keyboard",
        DeviceKind.Other => "other",
        _ => "mouse",
    };

    private static readonly string[] KeyboardWords = ["keyboard", "keeb", "keys", "teclado"];
    private static readonly string[] MouseWords = ["mouse", "mice", "trackball", "rat\u00f3n", "raton"];

    /// <summary>
    /// Tipo a partir del nombre del producto y de las colecciones del dispositivo físico. Un receptor de mouse
    /// gaming suele declarar también un teclado (macros): el nombre manda si es claro; si no, mouse antes que teclado.
    /// </summary>
    public static DeviceKind? Infer(string product, IEnumerable<(int Page, int Usage)> collections)
    {
        var name = product.ToLowerInvariant();
        var keyboardName = KeyboardWords.Any(name.Contains);
        var mouseName = MouseWords.Any(name.Contains);
        if (keyboardName && !mouseName) return DeviceKind.Keyboard;
        if (mouseName) return DeviceKind.Mouse;
        var list = collections.ToList();
        if (list.Contains((0x01, 0x02))) return DeviceKind.Mouse;
        if (list.Contains((0x01, 0x06))) return DeviceKind.Keyboard;
        return null;
    }
}

/// <summary>
/// Campo de batería estándar de HID encontrado en las caps de una colección: Battery Strength (<c>0x06:0x20</c>) o,
/// del Battery System <c>0x85</c>, AbsoluteStateOfCharge <c>0x65</c> / RemainingCapacity <c>0x66</c>.
/// Equivale a <c>HIDBatteryFields</c> de macOS.
/// </summary>
public sealed record StandardBatteryCaps(bool Feature, byte ReportId, int UsagePage, int Usage, int LogicalMin, int LogicalMax, int BitSize)
{
    public static readonly (int Page, int Usage)[] LevelUsages = [(0x06, 0x20), (0x85, 0x65), (0x85, 0x66)];

    /// <summary>El campo preferido: por orden de uso y, a igual uso, feature antes que input.</summary>
    public static StandardBatteryCaps? Choose(IEnumerable<StandardBatteryCaps> caps)
    {
        var list = caps.Where(c => c.LogicalMax > c.LogicalMin).ToList();
        foreach (var (page, usage) in LevelUsages)
        {
            var match = list.Where(c => c.UsagePage == page && c.Usage == usage).OrderBy(c => c.Feature ? 0 : 1).FirstOrDefault();
            if (match is not null) return match;
        }
        return null;
    }

    /// <summary>Corrige el máximo lógico mal codificado con signo (p. ej. <c>25 FF</c> = -1 con mínimo 0).</summary>
    public static int FixLogicalMax(int min, int max, int bitSize) =>
        min >= 0 && max < min && bitSize is > 0 and < 32 ? (int)(max & ((1L << bitSize) - 1)) : max;

    /// <summary>Valor crudo → porcentaje (0…100) o <c>null</c> si está fuera de rango.</summary>
    public int? ToPercent(long raw)
    {
        int percent;
        if (LogicalMin == 0 && LogicalMax == 100) percent = (int)raw;
        else
        {
            var span = LogicalMax - LogicalMin;
            if (span <= 0) return null;
            percent = (int)Math.Round((raw - LogicalMin) * 100.0 / span, MidpointRounding.AwayFromZero);
        }
        return percent is >= 0 and <= 100 ? percent : null;
    }
}

/// <summary>Resultado de una consulta de batería.</summary>
/// <param name="Percent">Porcentaje de carga (0…100).</param>
/// <param name="Charging"><c>true</c> cargando, <c>false</c> descargando, <c>null</c> si el protocolo no lo informa.</param>
/// <param name="DeviceName">Nombre del mouse si el protocolo lo informa.</param>
/// <param name="Verified">El modelo leído está verificado en hardware real aunque el driver sea
/// experimental (p. ej. Attack Shark X8 Plus, confirmado por la comunidad en el issue #1).</param>
public sealed record BatteryReading(int Percent, bool? Charging = null, string? DeviceName = null, bool Verified = false);

/// <summary>
/// Una colección HID (top-level collection) enumerada por SetupAPI.
/// </summary>
/// <remarks>
/// Los tamaños de report son los de <c>HidP_GetCaps</c>: en Windows <b>siempre incluyen el byte de report ID</b>
/// (0x00 si el dispositivo no usa IDs). Por eso son 1 mayores que los de macOS para reports sin ID
/// (p. ej. 65 en vez de 64); los drivers comparan con "≥", así que el criterio de coincidencia es el mismo.
/// </remarks>
public sealed record HidDeviceInfo
{
    public required string Path { get; init; }
    public required int VendorId { get; init; }
    public required int ProductId { get; init; }
    public required int UsagePage { get; init; }
    public required int Usage { get; init; }
    public string Product { get; init; } = "";
    public string Manufacturer { get; init; } = "";
    /// <summary>"USB", "Bluetooth", "Bluetooth LE" u "Other".</summary>
    public string Transport { get; init; } = "";
    /// <summary>Clave del dispositivo físico (instancia USB/BT padre), para agrupar sus colecciones.</summary>
    public string ContainerKey { get; init; } = "";
    /// <summary>Nodo del árbol de dispositivos (DEVINST) de la colección, para leer propiedades del sistema.</summary>
    public int DevInst { get; init; }
    public int MaxInputReportSize { get; init; }
    public int MaxOutputReportSize { get; init; }
    public int MaxFeatureReportSize { get; init; }
    public bool InputUsesReportIds { get; init; }
    public bool OutputUsesReportIds { get; init; }
    public bool FeatureUsesReportIds { get; init; }

    public bool IsVendorDefined => UsagePage >= 0xFF00;
    public bool IsMouse => UsagePage == 0x01 && Usage == 0x02;
    public bool IsKeyboard => UsagePage == 0x01 && Usage == 0x06;
    /// <summary>Campo de batería estándar de HID de esta colección, si lo declara (ver <see cref="StandardBatteryCaps"/>).</summary>
    public StandardBatteryCaps? StandardBattery { get; init; }
    public string VidPid => $"{VendorId:X4}:{ProductId:X4}";
}

/// <summary>Último estado conocido de un mouse.</summary>
public sealed class MouseState
{
    public int? Percent { get; set; }
    public bool? Charging { get; set; }
    public string? ModelName { get; set; }
    /// <summary>El modelo leído está verificado (ver <see cref="BatteryReading.Verified"/>).</summary>
    public bool Verified { get; set; }
    public DateTime? Updated { get; set; }
    /// <summary>La última consulta falló y se muestra un valor guardado (mouse dormido o apagado).</summary>
    public bool Stale { get; set; }
}
