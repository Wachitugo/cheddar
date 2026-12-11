using Cheddar.Core.Hid;

namespace Cheddar.Core.Drivers;

/// <summary>
/// Mouses y teclados Bluetooth (clásico y LE) que Windows ya conoce: el sistema publica la batería en la propiedad de dispositivo
/// <c>DEVPKEY_Bluetooth_Battery</c> (<c>{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2</c>, un byte 0…100), la misma que
/// muestra Configuración → Bluetooth. Se lee en el nodo del mouse o en sus padres. No se envía nada al dispositivo.
/// </summary>
/// <remarks>Equivale a <c>GenericHIDBatteryDriver</c> de macOS (propiedad <c>BatteryPercent</c>). Experimental en Windows.</remarks>
public sealed class BluetoothBatteryDriver : IBatteryDriver
{
    public string Id => "bluetooth-battery";
    public string DisplayName => "Windows Bluetooth battery";
    public string Brand => "Bluetooth";
    public DriverStatus Status => DriverStatus.Experimental;

    private static Native.DEVPROPKEY BatteryKey => new() { fmtid = new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"), pid = 2 };
    private const uint DEVPROP_TYPE_BYTE = 0x03;

    public bool Matches(HidDeviceInfo info) =>
        (info.IsMouse || info.IsKeyboard) && info.Transport.StartsWith("Bluetooth", StringComparison.Ordinal)
        && BatteryPercent(info.DevInst) is not null;

    public string BrandFor(HidDeviceInfo info) => string.IsNullOrEmpty(info.Manufacturer) ? Brand : info.Manufacturer;

    public BatteryReading? Read(HidDeviceInfo info) => BatteryPercent(info.DevInst) is { } p ? new BatteryReading(p) : null;

    /// <summary>Busca la propiedad de batería subiendo hasta 5 niveles por el árbol de dispositivos.</summary>
    public static int? BatteryPercent(int devInst)
    {
        var current = devInst;
        for (var depth = 0; depth < 5 && current != 0; depth++)
        {
            if (ReadBatteryProperty(current) is { } value) return value;
            if (Native.CM_Get_Parent(out var parent, current, 0) != Native.CR_SUCCESS) break;
            current = parent;
        }
        return null;
    }

    private static int? ReadBatteryProperty(int devInst)
    {
        var key = BatteryKey;
        var buffer = new byte[4];
        var size = (uint)buffer.Length;
        if (Native.CM_Get_DevNode_Property(devInst, ref key, out var type, buffer, ref size, 0) != Native.CR_SUCCESS) return null;
        return ParseProperty(type, buffer, size);
    }

    /// <summary>La propiedad es <c>DEVPROP_TYPE_BYTE</c> con un valor 0…100.</summary>
    public static int? ParseProperty(uint type, byte[] buffer, uint size) =>
        type == DEVPROP_TYPE_BYTE && size >= 1 && buffer[0] <= 100 ? buffer[0] : null;
}
