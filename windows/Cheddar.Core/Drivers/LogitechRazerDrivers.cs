using Cheddar.Core.Hid;

namespace Cheddar.Core.Drivers;

/// <summary>
/// Logitech HID++ 2.0 (receptores Unifying / Bolt / Lightspeed y conexión directa), implementado desde la especificación pública.
/// Long report <c>0x11</c> en la colección <c>0xFF00/0x02</c>; batería por <c>0x1004</c>, <c>0x1000</c> o <c>0x1001</c>.
/// </summary>
/// <remarks>En Windows los reports cortos (<c>0x10</c>) llegan por otra colección; los errores HID++ 1.0 terminan en timeout.</remarks>
public sealed class LogitechHidppDriver : IBatteryDriver
{
    public string Id => "logitech-hidpp20";
    public string DisplayName => "Logitech (HID++ 2.0)";
    public string Brand => "Logitech";
    public DriverStatus Status => DriverStatus.Experimental;

    public const byte LongReportId = 0x11;
    public const byte SoftwareId = 0x0B;
    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(300);

    public bool Matches(HidDeviceInfo info) => info.VendorId == 0x046D && info.UsagePage == 0xFF00 && info.Usage == 0x02;

    public BatteryReading? Read(HidDeviceInfo info)
    {
        using var channel = HidChannel.Open(info);
        if (channel is null) return null;
        var isReceiver = info.Product.Contains("receiver", StringComparison.OrdinalIgnoreCase);
        byte[] indices = isReceiver ? [1, 2, 3, 4, 5, 6] : [0xFF, 1, 2, 3, 4, 5, 6];
        foreach (var index in indices)
        {
            if (ReadBattery(channel, index) is { } reading) return reading;
        }
        return null;
    }

    private static BatteryReading? ReadBattery(HidChannel channel, byte deviceIndex)
    {
        if (FeatureIndex(channel, deviceIndex, 0x1004) is not { } unified) return null;
        if (unified != 0 && Request(channel, deviceIndex, unified, 1) is { } p && p[0] <= 100)
            return new BatteryReading(p[0], p[2] is 1 or 2);
        if (FeatureIndex(channel, deviceIndex, 0x1000) is { } level && level != 0
            && Request(channel, deviceIndex, level, 0) is { } q && q[0] is >= 1 and <= 100)
            return new BatteryReading(q[0], q[2] is 1 or 2);
        if (FeatureIndex(channel, deviceIndex, 0x1001) is { } voltage && voltage != 0
            && Request(channel, deviceIndex, voltage, 0) is { } v)
        {
            var millivolts = v[0] << 8 | v[1];
            if (millivolts <= 0) return null;
            return new BatteryReading(PercentFromMillivolts(millivolts), (v[2] & 0x80) != 0);
        }
        return null;
    }

    private static byte? FeatureIndex(HidChannel channel, byte deviceIndex, ushort feature) =>
        Request(channel, deviceIndex, 0x00, 0, [(byte)(feature >> 8), (byte)(feature & 0xFF)]) is { } p ? p[0] : null;

    /// <summary>Envía una petición y devuelve los 16 bytes de parámetros de la respuesta.</summary>
    private static byte[]? Request(HidChannel channel, byte deviceIndex, byte featureIndex, byte function, byte[]? parameters = null)
    {
        var report = new byte[20];
        report[0] = LongReportId;
        report[1] = deviceIndex;
        report[2] = featureIndex;
        report[3] = (byte)(function << 4 | SoftwareId);
        if (parameters is not null) parameters.AsSpan(0, Math.Min(parameters.Length, 16)).CopyTo(report.AsSpan(4));

        var result = channel.Listen(Timeout, () => channel.SetOutput(LongReportId, report), frame =>
        {
            if (frame.Length < 7 || (frame[0] != 0x10 && frame[0] != 0x11) || frame[1] != deviceIndex) return null;
            if (frame[2] is 0x8F or 0xFF) return frame[3] == featureIndex ? Array.Empty<byte>() : null;
            if (frame[0] != 0x11 || frame.Length < 20 || frame[2] != featureIndex || frame[3] != report[3]) return null;
            return frame[4..20];
        });
        return result is { Length: > 0 } ? result : null;
    }

    /// <summary>Curva aproximada de una celda LiPo 1S (mV → %), interpolada linealmente.</summary>
    public static int PercentFromMillivolts(int mv)
    {
        (int Mv, int Pct)[] curve =
        [
            (4150, 100), (4050, 90), (3970, 80), (3900, 70), (3840, 60),
            (3800, 50), (3770, 40), (3740, 30), (3700, 20), (3650, 10), (3500, 0),
        ];
        if (mv >= curve[0].Mv) return 100;
        for (var i = 0; i < curve.Length - 1; i++)
        {
            var (high, low) = (curve[i], curve[i + 1]);
            if (mv < low.Mv) continue;
            var t = (double)(mv - low.Mv) / (high.Mv - low.Mv);
            return low.Pct + (int)Math.Round((high.Pct - low.Pct) * t, MidpointRounding.AwayFromZero);
        }
        return 0;
    }
}

/// <summary>
/// Razer (VID <c>0x1532</c>), feature reports de 90 bytes (formato documentado por openrazer, reimplementado).
/// Batería: clase <c>0x07</c> comando <c>0x80</c>; carga: <c>0x84</c>. CRC = XOR de los bytes 2…87.
/// </summary>
public sealed class RazerDriver : IBatteryDriver
{
    public string Id => "razer";
    public string DisplayName => "Razer";
    public string Brand => "Razer";
    public DriverStatus Status => DriverStatus.Experimental;

    public const int ReportLength = 90;
    public static readonly byte[] TransactionIds = [0x1F, 0xFF, 0x3F];

    public bool Matches(HidDeviceInfo info) =>
        info.VendorId == 0x1532 && info.IsMouse && info.MaxFeatureReportSize >= ReportLength;

    public BatteryReading? Read(HidDeviceInfo info)
    {
        // La colección de mouse se abre sin acceso (Windows la reserva), pero los feature reports funcionan igual.
        using var channel = HidChannel.Open(info);
        if (channel is null) return null;
        foreach (var transaction in TransactionIds)
        {
            if (Query(channel, transaction, 0x80) is not { } level) continue;
            var charging = Query(channel, transaction, 0x84) is { } c ? c == 1 : (bool?)null;
            return new BatteryReading((int)Math.Round(level / 255.0 * 100, MidpointRounding.AwayFromZero), charging);
        }
        return null;
    }

    private static byte? Query(HidChannel channel, byte transaction, byte command)
    {
        var request = MakeReport(transaction, 0x07, command, 0x02);
        if (!channel.SetFeature(0, request)) return null;
        for (var i = 0; i < 3; i++)
        {
            Wait.Ms(50);
            if (channel.GetFeature(0, ReportLength + 1) is not { } r) continue;
            if (r.Length == ReportLength + 1 && r[0] == 0 && r[1] != 0) r = r[1..];
            if (r.Length < 10 || r[1] != transaction || r[6] != 0x07 || r[7] != command) continue;
            switch (r[0])
            {
                case 0x02: return r[9];
                case 0x01: continue;
                default: return null;
            }
        }
        return null;
    }

    public static byte[] MakeReport(byte transaction, byte commandClass, byte command, byte dataSize)
    {
        var r = new byte[ReportLength];
        r[1] = transaction;
        r[5] = dataSize;
        r[6] = commandClass;
        r[7] = command;
        byte crc = 0;
        for (var i = 2; i < 88; i++) crc ^= r[i];
        r[88] = crc;
        return r;
    }
}
