using Cheddar.Core.Hid;

namespace Cheddar.Core.Drivers;

/// <summary>
/// Receptores Compx / Nordic de la familia "web driver" (ATK HUB, Pulsar, VXE, LAMZU, VGN, Zaopin, Teevolution…):
/// colección <c>0xFF02/0x0002</c>, report ID <c>0x08</c>, paquete de 16 bytes con checksum
/// <c>0x55 − (0x08 + suma(bytes 0…14))</c>. Batería = comando <c>0x04</c>.
/// </summary>
public sealed class CompxDriver : IBatteryDriver
{
    public string Id => $"compx-{Brand.ToLowerInvariant().Replace(" ", "-").Replace("/", "")}";
    public string DisplayName => $"{Brand} (Compx receiver)";
    public string Brand { get; }
    public DriverStatus Status => DriverStatus.Experimental;

    /// <summary>Clave <c>VID &lt;&lt; 16 | PID</c> → nombre. Vacío = cualquier PID de <see cref="VendorIds"/>.</summary>
    public IReadOnlyDictionary<int, string> Models { get; }
    public IReadOnlySet<int> VendorIds { get; }

    private CompxDriver(string brand, Dictionary<int, string> models, HashSet<int>? vendorIds = null)
    {
        Brand = brand;
        Models = models;
        VendorIds = vendorIds ?? [];
    }

    public static int Key(int vid, int pid) => vid << 16 | pid;

    public static readonly CompxDriver Pulsar = new("Pulsar", new()
    {
        [Key(0x3710, 0x5406)] = "Pulsar (8K Dongle Gen.2)",
        [Key(0x3710, 0x3414)] = "Pulsar X2 CrazyLight Mini",
        [Key(0x3710, 0x3510)] = "Pulsar X2N CrazyLight",
        [Key(0x3554, 0xF508)] = "Pulsar X2 V2 Mini",
        [Key(0x3554, 0xF507)] = "Pulsar X2 V2 Mini",
    });

    public static readonly CompxDriver Vxe = new("VXE / ATK", new()
    {
        [Key(0x3554, 0xF58A)] = "VXE R1 Pro / Pro Max",
        [Key(0x3554, 0xF58C)] = "VXE R1 Pro Max",
        [Key(0x3554, 0xF58F)] = "VXE R1",
        [Key(0x373B, 0x1272)] = "VXE R1 Pro",
        [Key(0x373B, 0x1273)] = "VXE R1 Pro Max",
        [Key(0x373B, 0x1085)] = "VXE R1 SE+",
        [Key(0x373B, 0x101A)] = "ATK X1 Pro",
        [Key(0x373B, 0x101B)] = "ATK Fire X 8K",
    });

    public static readonly CompxDriver Lamzu = new("LAMZU", new()
    {
        [Key(0x3554, 0xF50D)] = "LAMZU Atlantis V2",
        [Key(0x3554, 0xF50F)] = "LAMZU Atlantis / Thorn",
    });

    public static readonly CompxDriver Vgn = new("VGN", new()
    {
        [Key(0x3554, 0xF505)] = "VGN Dragonfly",
        [Key(0x3554, 0xF506)] = "VGN Dragonfly",
    });

    public static readonly CompxDriver Zaopin = new("Zaopin", new()
    {
        [Key(0x3554, 0xF527)] = "Zaopin Z2 4K",
        [Key(0x3554, 0xF526)] = "Zaopin Z2 4K",
    });

    public static readonly CompxDriver Teevolution = new("Teevolution", new()
    {
        [Key(0x3554, 0xF523)] = "Teevolution Terra Pro",
        [Key(0x3554, 0xF520)] = "Teevolution Terra Pro",
    });

    /// <summary>Cualquier otro receptor de estos fabricantes con la misma colección.</summary>
    public static readonly CompxDriver Generic = new("Compx", [], [0x3554, 0x373B, 0x3710]);

    public static readonly IReadOnlyList<CompxDriver> All = [Pulsar, Vxe, Lamzu, Vgn, Zaopin, Teevolution, Generic];

    public const byte ReportId = 0x08;
    public const int PacketLength = 16;

    public bool Matches(HidDeviceInfo info)
    {
        if (info.UsagePage != 0xFF02 || info.Usage != 0x0002 || info.MaxOutputReportSize < PacketLength) return false;
        return Models.Count == 0 ? VendorIds.Contains(info.VendorId) : Models.ContainsKey(Key(info.VendorId, info.ProductId));
    }

    public string? ModelName(HidDeviceInfo info) =>
        Models.GetValueOrDefault(Key(info.VendorId, info.ProductId)) ?? (Models.Count == 0 ? "Mouse with Compx receiver" : null);

    public BatteryReading? Read(HidDeviceInfo info)
    {
        using var channel = HidChannel.Open(info);
        if (channel is null) return null;
        var request = MakeRequest(0x04);
        for (var i = 0; i < 2; i++)
        {
            var reading = channel.Listen(TimeSpan.FromMilliseconds(600), () => channel.SetOutput(ReportId, request), Parse);
            if (reading is not null) return reading;
        }
        return null;
    }

    public static byte Checksum(ReadOnlySpan<byte> packet)
    {
        var sum = ReportId;
        foreach (var b in packet) sum += b;
        return unchecked((byte)(0x55 - sum));
    }

    /// <summary><c>08</c> + paquete de 16 bytes con checksum.</summary>
    public static byte[] MakeRequest(byte command)
    {
        var packet = new byte[PacketLength];
        packet[0] = command;
        packet[15] = Checksum(packet.AsSpan(0, 15));
        return [ReportId, .. packet];
    }

    public static BatteryReading? Parse(byte[] raw)
    {
        var p = raw.Length >= PacketLength + 1 && raw[0] == ReportId ? raw[1..] : raw;
        if (p.Length < PacketLength || p[0] != 0x04 || p[1] != 0x00 || p[15] != Checksum(p.AsSpan(0, 15)) || p[5] > 100) return null;
        bool? charging = p[6] <= 2 ? p[6] != 0 : null;
        return new BatteryReading(p[5], charging);
    }
}
