using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;

namespace Cheddar.Core.Bluetooth;

/// <summary>Un mouse Bluetooth LE que publica el servicio GATT Battery (<c>0x180F</c>).</summary>
public sealed record BluetoothMouse(string Id, string Name);

/// <summary>
/// Mouses Bluetooth LE: Windows expone el servicio estándar Battery (<c>0x180F</c>) y su característica
/// Battery Level (<c>0x2A19</c>). No se envía nada propietario al dispositivo. <b>Experimental</b>.
/// </summary>
/// <remarks>Solo se listan dispositivos cuya apariencia BLE sea "HID / Mouse" (o HID con "mouse" en el nombre), para no mezclar auriculares.</remarks>
public static class BluetoothBattery
{
    public const string DriverId = "bluetooth-le-battery";

    public static IReadOnlyList<BluetoothMouse> FindMice(TimeSpan timeout)
    {
        try
        {
            return FindMiceAsync().WaitAsync(timeout).GetAwaiter().GetResult();
        }
        catch
        {
            return [];
        }
    }

    private static async Task<IReadOnlyList<BluetoothMouse>> FindMiceAsync()
    {
        var selector = GattDeviceService.GetDeviceSelectorFromUuid(GattServiceUuids.Battery);
        var services = await DeviceInformation.FindAllAsync(selector);
        var result = new List<BluetoothMouse>();
        foreach (var service in services)
        {
            try
            {
                using var gatt = await GattDeviceService.FromIdAsync(service.Id);
                if (gatt?.Device is not { } device) continue;
                var appearance = device.Appearance;
                var isMouse = appearance.SubCategory == BluetoothLEAppearanceSubcategories.Mouse
                    || (appearance.Category == BluetoothLEAppearanceCategories.HumanInterfaceDevice
                        && device.Name.Contains("mouse", StringComparison.OrdinalIgnoreCase));
                if (!isMouse) continue;
                result.Add(new BluetoothMouse(service.Id, string.IsNullOrWhiteSpace(device.Name) ? service.Name : device.Name));
            }
            catch
            {
                // Acceso denegado o dispositivo desconectado: se omite.
            }
        }
        return result;
    }

    public static BatteryReading? Read(BluetoothMouse mouse, TimeSpan timeout)
    {
        try
        {
            return ReadAsync(mouse).WaitAsync(timeout).GetAwaiter().GetResult();
        }
        catch
        {
            return null;
        }
    }

    private static async Task<BatteryReading?> ReadAsync(BluetoothMouse mouse)
    {
        using var gatt = await GattDeviceService.FromIdAsync(mouse.Id);
        if (gatt is null) return null;
        var characteristics = await gatt.GetCharacteristicsForUuidAsync(GattCharacteristicUuids.BatteryLevel, BluetoothCacheMode.Uncached);
        if (characteristics.Status != GattCommunicationStatus.Success || characteristics.Characteristics.Count == 0) return null;
        var value = await characteristics.Characteristics[0].ReadValueAsync(BluetoothCacheMode.Uncached);
        if (value.Status != GattCommunicationStatus.Success || value.Value.Length < 1) return null;
        var bytes = new byte[value.Value.Length];
        using (var reader = Windows.Storage.Streams.DataReader.FromBuffer(value.Value)) reader.ReadBytes(bytes);
        return ParseLevel(bytes);
    }

    /// <summary>Battery Level (<c>0x2A19</c>): un byte 0…100.</summary>
    public static BatteryReading? ParseLevel(byte[] value) =>
        value.Length >= 1 && value[0] <= 100 ? new BatteryReading(value[0]) : null;
}
