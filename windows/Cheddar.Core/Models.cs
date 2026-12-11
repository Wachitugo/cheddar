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
