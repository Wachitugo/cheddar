using Cheddar.Core.Hid;

namespace Cheddar.Core.Drivers;

/// <summary>
/// Mouses y teclados que informan la batería con los usos <b>estándar</b> de HID (Battery Strength <c>0x06:0x20</c>
/// o Battery System <c>0x85</c>). Port de <c>StandardHIDBatteryDriver</c> de macOS.
/// </summary>
/// <remarks>Solo lectura: <c>HidD_GetFeature</c> / <c>HidD_GetInputReport</c> o espera a que el dispositivo envíe el
/// report. Nunca envía <c>SET_REPORT</c>. <see cref="DeviceManager"/> solo lo usa si el dispositivo físico tiene una
/// colección de mouse o teclado (así se excluyen UPS y otros "power devices").</remarks>
public sealed class StandardHidBatteryDriver : IBatteryDriver
{
    public string Id => "hid-standard-battery";
    public string DisplayName => "Standard HID battery";
    public string Brand => "HID";
    public DriverStatus Status => DriverStatus.Experimental;

    public bool Matches(HidDeviceInfo info) =>
        info.StandardBattery is not null && info.UsagePage is not (0x84 or 0x85);

    public string BrandFor(HidDeviceInfo info) => string.IsNullOrEmpty(info.Manufacturer) ? Brand : info.Manufacturer;

    public BatteryReading? Read(HidDeviceInfo info)
    {
        if (info.StandardBattery is not { } caps) return null;
        using var channel = HidChannel.Open(info);
        if (channel is null) return null;
        var raw = channel.GetUsageValue(caps.Feature, caps.ReportId, caps.UsagePage, caps.Usage);
        if (raw is null && !caps.Feature)
            raw = channel.ListenUsageValue(TimeSpan.FromSeconds(1.5), caps.ReportId, caps.UsagePage, caps.Usage);
        return raw is { } value && caps.ToPercent(value) is { } percent ? new BatteryReading(percent) : null;
    }
}

/// <summary>
/// Dispositivos que Cheddar reconoce pero cuya batería todavía no sabe leer (falta una captura del protocolo).
/// Se muestran con un enlace al issue donde ayudar; no se les envía nada.
/// </summary>
public sealed class KnownUnsupportedDriver(string id, string displayName, string brand, int vendorId, int[] productIds,
    DeviceKind kind, string helpUrl) : IBatteryDriver
{
    public static readonly KnownUnsupportedDriver KeychronLink = new(
        "keychron-link", "Keychron (Link receiver)", "Keychron", 0x3434, [0xD031], DeviceKind.Keyboard,
        "https://github.com/Wachitugo/cheddar/issues/2");

    public string Id => id;
    public string DisplayName => displayName;
    public string Brand => brand;
    public DriverStatus Status => DriverStatus.Experimental;
    public string? HelpUrl => helpUrl;

    public bool Matches(HidDeviceInfo info) => info.VendorId == vendorId && productIds.Contains(info.ProductId);
    public string? ModelName(HidDeviceInfo info) => displayName;
    public DeviceKind? Kind(HidDeviceInfo info) => kind;
    public BatteryReading? Read(HidDeviceInfo info) => null;
}
