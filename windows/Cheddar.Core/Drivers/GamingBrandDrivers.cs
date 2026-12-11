using Cheddar.Core.Hid;

namespace Cheddar.Core.Drivers;

/// <summary>
/// SteelSeries (VID <c>0x1038</c>): Aerox 3/5/9, Prime (Mini), Rival 3 Wireless y Rival 650 Wireless.
/// Protocolo de rivalcfg (WTFPL), reimplementado: colección <c>0xFFC0</c>, output sin ID de 64 bytes.
/// </summary>
public sealed class SteelSeriesDriver : IBatteryDriver
{
    public string Id => "steelseries";
    public string DisplayName => "SteelSeries";
    public string Brand => "SteelSeries";
    public DriverStatus Status => DriverStatus.Experimental;

    public enum Family { AeroxWired, AeroxWireless, Rival }

    public static readonly Dictionary<int, (string Name, Family Family)> Models = new()
    {
        [0x183A] = ("SteelSeries Aerox 3 Wireless", Family.AeroxWired),
        [0x1838] = ("SteelSeries Aerox 3 Wireless", Family.AeroxWireless),
        [0x187A] = ("SteelSeries Aerox 3 Wireless CS2", Family.AeroxWired),
        [0x1878] = ("SteelSeries Aerox 3 Wireless CS2", Family.AeroxWireless),
        [0x1854] = ("SteelSeries Aerox 5 Wireless", Family.AeroxWired),
        [0x1852] = ("SteelSeries Aerox 5 Wireless", Family.AeroxWireless),
        [0x185E] = ("SteelSeries Aerox 5 Wireless Destiny 2", Family.AeroxWired),
        [0x185C] = ("SteelSeries Aerox 5 Wireless Destiny 2", Family.AeroxWireless),
        [0x1862] = ("SteelSeries Aerox 5 Wireless Diablo IV", Family.AeroxWired),
        [0x1860] = ("SteelSeries Aerox 5 Wireless Diablo IV", Family.AeroxWireless),
        [0x185A] = ("SteelSeries Aerox 9 Wireless", Family.AeroxWired),
        [0x1858] = ("SteelSeries Aerox 9 Wireless", Family.AeroxWireless),
        [0x1876] = ("SteelSeries Aerox 9 Wireless WOW", Family.AeroxWired),
        [0x1874] = ("SteelSeries Aerox 9 Wireless WOW", Family.AeroxWireless),
        [0x1842] = ("SteelSeries Prime Wireless", Family.AeroxWired),
        [0x1840] = ("SteelSeries Prime Wireless", Family.AeroxWireless),
        [0x184A] = ("SteelSeries Prime Mini Wireless", Family.AeroxWired),
        [0x1848] = ("SteelSeries Prime Mini Wireless", Family.AeroxWireless),
        [0x1830] = ("SteelSeries Rival 3 Wireless", Family.Rival),
        [0x1872] = ("SteelSeries Rival 3 Wireless Gen 2", Family.Rival),
        [0x1726] = ("SteelSeries Rival 650 Wireless", Family.Rival),
        [0x172B] = ("SteelSeries Rival 650 Wireless", Family.Rival),
    };

    public bool Matches(HidDeviceInfo info) =>
        info.VendorId == 0x1038 && Models.ContainsKey(info.ProductId) && info.UsagePage == 0xFFC0 && info.MaxOutputReportSize > 0;

    public string? ModelName(HidDeviceInfo info) => Models.TryGetValue(info.ProductId, out var m) ? m.Name : null;

    public BatteryReading? Read(HidDeviceInfo info)
    {
        if (!Models.TryGetValue(info.ProductId, out var model)) return null;
        using var channel = HidChannel.Open(info);
        if (channel is null) return null;
        byte[] command = model.Family switch
        {
            Family.AeroxWireless => [0xD2],
            Family.AeroxWired => [0x92],
            _ => [0xAA, 0x01],
        };
        var request = new byte[64];
        command.CopyTo(request, 0);
        for (var i = 0; i < 2; i++)
        {
            var reading = channel.Listen(TimeSpan.FromMilliseconds(600), () => channel.SetOutput(0, request),
                raw => model.Family == Family.Rival ? ParseRival(raw) : ParseAerox(raw, command[0]));
            if (reading is not null) return reading;
        }
        return null;
    }

    /// <summary>Respuesta <c>&lt;eco&gt; &lt;nivel&gt;</c>: bit 7 = cargando, bits 0…6 = paso 1…21 (o % directo si &gt; 21).</summary>
    public static BatteryReading? ParseAerox(byte[] raw, byte command)
    {
        var r = raw.Length > 2 && raw[0] == 0 && raw[1] == command ? raw[1..] : raw;
        if (r.Length < 2 || r[0] != command) return null;
        var value = r[1] & 0x7F;
        if (value <= 0) return null;
        var percent = value <= 21 ? (value - 1) * 5 : value;
        if (percent is < 0 or > 100) return null;
        return new BatteryReading(percent, (r[1] & 0x80) != 0);
    }

    /// <summary>Respuesta con eco <c>AA &lt;nivel&gt; ? &lt;carga&gt;</c> o de 3 bytes <c>&lt;nivel&gt; ? &lt;carga&gt;</c>.</summary>
    public static BatteryReading? ParseRival(byte[] raw)
    {
        var r = raw.Length > 3 && raw[0] == 0 && raw[1] == 0xAA ? raw[1..] : raw;
        if (r.Length >= 4 && r[0] == 0xAA)
            return r[1] is >= 1 and <= 100 ? new BatteryReading(r[1], r[3] != 0) : null;
        if (r.Length < 3 || r[0] is < 1 or > 100 || r[2] > 1) return null;
        return new BatteryReading(r[0], r[2] == 1);
    }
}

/// <summary>HyperX (VID <c>0x03F0</c>): Pulsefire Haste Wireless (protocolo <c>51</c>) y Haste 2 Wireless (NGENUITY).</summary>
public sealed class HyperXDriver : IBatteryDriver
{
    public string Id => "hyperx";
    public string DisplayName => "HyperX";
    public string Brand => "HyperX";
    public DriverStatus Status => DriverStatus.Experimental;

    public enum Kind { Haste, Ngenuity }

    public static readonly Dictionary<int, (string Name, Kind Proto)> Models = new()
    {
        [0x028E] = ("HyperX Pulsefire Haste Wireless", Kind.Haste),
        [0x048E] = ("HyperX Pulsefire Haste Wireless", Kind.Haste),
        [0x0D97] = ("HyperX Pulsefire Haste 2 Wireless", Kind.Ngenuity),
        [0x0F98] = ("HyperX Pulsefire Haste 2 Wireless", Kind.Ngenuity),
    };

    public bool Matches(HidDeviceInfo info) =>
        info.VendorId == 0x03F0 && Models.ContainsKey(info.ProductId) && info.UsagePage == 0xFF00 && info.MaxOutputReportSize > 0;

    public string? ModelName(HidDeviceInfo info) => Models.TryGetValue(info.ProductId, out var m) ? m.Name : null;

    public BatteryReading? Read(HidDeviceInfo info)
    {
        if (!Models.TryGetValue(info.ProductId, out var model)) return null;
        using var channel = HidChannel.Open(info);
        if (channel is null) return null;
        var request = new byte[Math.Max(info.MaxOutputReportSize, 64)];
        if (model.Proto == Kind.Haste)
        {
            request[0] = 0x51;
            return channel.Listen(TimeSpan.FromMilliseconds(800), () => channel.SetOutput(0, request), ParseHaste);
        }
        request[0] = 0x50;
        request[1] = 0x02;
        return channel.Listen(TimeSpan.FromMilliseconds(800), () => channel.SetOutput(0x50, request), ParseNgenuity);
    }

    public static BatteryReading? ParseHaste(byte[] raw)
    {
        var r = raw.Length > 6 && raw[0] == 0 && raw[1] == 0x51 ? raw[1..] : raw;
        if (r.Length < 6 || r[0] != 0x51) return null;
        if (r[3] == 0x02 && r[4] == 0xEC) return null; // "sin datos": mouse dormido
        if (r[4] is < 1 or > 100) return null;
        return new BatteryReading(r[4], r[5] <= 2 ? r[5] != 0 : null);
    }

    public static BatteryReading? ParseNgenuity(byte[] r)
    {
        if (r.Length < 4 || r[0] != 0x51 || r[1] != 0x02 || r[2] > 100) return null;
        bool? charging = r[3] switch { 0 => false, 1 or 2 => true, _ => null };
        return new BatteryReading(r[2], charging);
    }
}

/// <summary>Receptores Sinowealth: Glorious Model O/O-/D/D- Wireless (<c>0x258A</c>) y LAMZU Maya X (<c>0x373E</c>).</summary>
public sealed class SinowealthDriver : IBatteryDriver
{
    public string Id => $"sinowealth-{Brand.ToLowerInvariant()}";
    public string DisplayName => "Glorious / LAMZU (Sinowealth)";
    public string Brand { get; }
    public DriverStatus Status => DriverStatus.Experimental;

    public int VendorId { get; }
    public IReadOnlyDictionary<int, string> Models { get; }
    private readonly HashSet<int> _usagePages;

    private SinowealthDriver(string brand, int vendorId, Dictionary<int, string> models, HashSet<int> usagePages)
    {
        Brand = brand;
        VendorId = vendorId;
        Models = models;
        _usagePages = usagePages;
    }

    public static readonly SinowealthDriver Glorious = new("Glorious", 0x258A, new()
    {
        [0x2022] = "Glorious Model O Wireless", [0x2011] = "Glorious Model O Wireless",
        [0x2024] = "Glorious Model O- Wireless", [0x2013] = "Glorious Model O- Wireless",
        [0x2023] = "Glorious Model D Wireless", [0x2012] = "Glorious Model D Wireless",
        [0x2025] = "Glorious Model D- Wireless", [0x2014] = "Glorious Model D- Wireless",
    }, [0xFFFF, 0xFFA0]);

    public static readonly SinowealthDriver LamzuMayaX = new("LAMZU", 0x373E, new()
    {
        [0x001E] = "LAMZU Maya X", [0x001C] = "LAMZU Maya X",
    }, [0xFFFF]);

    public const int ReportLength = 64;

    public bool Matches(HidDeviceInfo info) =>
        info.VendorId == VendorId && Models.ContainsKey(info.ProductId)
        && _usagePages.Contains(info.UsagePage) && info.MaxFeatureReportSize >= ReportLength;

    public string? ModelName(HidDeviceInfo info) => Models.GetValueOrDefault(info.ProductId);

    public BatteryReading? Read(HidDeviceInfo info)
    {
        using var channel = HidChannel.Open(info);
        if (channel is null) return null;
        var request = new byte[ReportLength];
        new byte[] { 0x00, 0x00, 0x02, 0x02, 0x00, 0x83 }.CopyTo(request, 0);
        for (var i = 0; i < 2; i++)
        {
            if (!channel.SetFeature(0, request)) return null;
            Wait.Ms(100);
            for (var j = 0; j < 3; j++)
            {
                if (channel.GetFeature(0, ReportLength) is { } r && Parse(r) is { } reading) return reading;
                Wait.Ms(80);
            }
        }
        return null;
    }

    public static BatteryReading? Parse(byte[] raw)
    {
        var r = raw.Length > 8 && raw[0] == 0 && raw[1] == 0xA1 && raw[6] == 0x83 ? raw[1..] : raw;
        if (r.Length < 8 || r[0] != 0xA1 || r[5] != 0x83 || r[7] > 100) return null;
        return new BatteryReading(r[7], r[6] != 0);
    }
}

/// <summary>Ninjutso Sora V3 (<c>093A:EB02</c> receptor, <c>093A:E010</c> cable), feature report <c>0x06</c> en <c>0xFF01</c>.</summary>
public sealed class NinjutsoDriver : IBatteryDriver
{
    public string Id => "ninjutso-sora-v3";
    public string DisplayName => "Ninjutso (NinjaForce)";
    public string Brand => "Ninjutso";
    public DriverStatus Status => DriverStatus.Experimental;

    public static readonly HashSet<int> ProductIds = [0xEB02, 0xE010];
    public const byte ReportId = 0x06;

    public bool Matches(HidDeviceInfo info) =>
        info.VendorId == 0x093A && ProductIds.Contains(info.ProductId) && info.UsagePage == 0xFF01 && info.MaxFeatureReportSize >= 9;

    public string? ModelName(HidDeviceInfo info) => "Ninjutso Sora V3";

    public BatteryReading? Read(HidDeviceInfo info)
    {
        using var channel = HidChannel.Open(info);
        if (channel is null) return null;
        if (Query(channel, 0x12) is not { } level || level > 100) return null;
        var charging = Query(channel, 0x11) is { } c && c <= 1 ? c == 1 : (bool?)null;
        return new BatteryReading(level, charging);
    }

    private static byte? Query(HidChannel channel, byte command)
    {
        var request = new byte[16];
        request[0] = ReportId;
        request[1] = command;
        request[4] = 0x01;
        if (!channel.SetFeature(ReportId, request)) return null;
        for (var i = 0; i < 4; i++)
        {
            Wait.Ms(40);
            if (channel.GetFeature(ReportId) is { } r && ParseValue(r, command) is { } value) return value;
        }
        return null;
    }

    public static byte? ParseValue(byte[] r, byte command) =>
        r.Length >= 9 && r[0] == ReportId && r[1] == command ? r[8] : null;
}

/// <summary>Darmoshark con chip Nordic (<c>1915:0723</c> receptor, <c>1915:073C</c> cable).</summary>
public sealed class DarmosharkDriver : IBatteryDriver
{
    public string Id => "darmoshark-nordic";
    public string DisplayName => "Darmoshark (receptor Nordic)";
    public string Brand => "Darmoshark";
    public DriverStatus Status => DriverStatus.Experimental;

    public const int ReceiverPid = 0x0723;
    public const int CablePid = 0x073C;

    public bool Matches(HidDeviceInfo info) =>
        info.VendorId == 0x1915 && info.ProductId is ReceiverPid or CablePid
        && info.UsagePage == 0xFF0A && info.Usage == 0x0001 && info.MaxOutputReportSize >= 64;

    public string? ModelName(HidDeviceInfo info) => "Darmoshark";

    public BatteryReading? Read(HidDeviceInfo info)
    {
        using var channel = HidChannel.Open(info);
        if (channel is null) return null;
        var request = MakeRequest(info.ProductId == ReceiverPid);
        return channel.Listen(TimeSpan.FromMilliseconds(800), () => channel.SetOutput(0, request), Parse);
    }

    public static byte[] MakeRequest(bool wireless)
    {
        var r = new byte[64];
        r[0] = (byte)(wireless ? 0x41 : 0x01);
        r[2] = 0x81;
        r[3] = 0x01;
        var sum = 0;
        for (var i = 0; i < 63; i++) sum += r[i];
        r[63] = unchecked((byte)(0xA1 - sum));
        return r;
    }

    public static BatteryReading? Parse(byte[] r)
    {
        if (r.Length < 12 || (r[0] & 0x3F) != 0x01 || r[3] != 0x01) return null;
        var level = r[6] == 0x15 && r[7] == 0x19 ? r[11] : r[6];
        return level is >= 1 and <= 100 ? new BatteryReading(level) : null;
    }
}
