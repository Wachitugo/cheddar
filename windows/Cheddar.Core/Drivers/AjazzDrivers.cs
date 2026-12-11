using Cheddar.Core.Hid;

namespace Cheddar.Core.Drivers;

/// <summary>
/// Receptores AJAZZ "2.4G 8K" con VID SONiX <c>0x3151</c> (AJ159 Pro, AJ159 APEX, AJ199…).
/// </summary>
/// <remarks>
/// SET_FEATURE id 0 con <c>[0xF7, 0…]</c> en la colección <c>0xFFFF/0x02</c>, esperar ~40 ms y GET_FEATURE id 0.
/// En Windows el buffer completo es <c>00 00 00 &lt;pct&gt; …</c> (65 bytes, % en <c>buffer[3]</c>);
/// <see cref="ReportCodec"/> quita el byte de ID y el parser lee <c>frame[2]</c>, igual que en macOS.
/// Verificado en macOS con el AJ159 Pro (<c>3151:402D</c>); en Windows, pendiente de prueba.
/// </remarks>
public sealed class AjazzSonix8KDriver : IBatteryDriver
{
    public string Id => "ajazz-sonix-8k";
    public string DisplayName => "AJAZZ (2.4G 8K receiver)";
    public string Brand => "AJAZZ";
    public DriverStatus Status => DriverStatus.Verified;

    public static readonly HashSet<int> KnownProductIds = [0x402D, 0x5007, 0x5008, 0x4026, 0x4027];
    public static readonly Dictionary<int, string> ModelNames = new() { [0x402D] = "AJAZZ AJ159 Pro", [0x5007] = "AJAZZ AJ159 APEX" };

    public string? ModelName(HidDeviceInfo info) => ModelNames.GetValueOrDefault(info.ProductId);

    public bool Matches(HidDeviceInfo info) =>
        info.VendorId == 0x3151 && info.UsagePage == 0xFFFF && info.Usage == 0x02
        && (KnownProductIds.Contains(info.ProductId) || info.Product.Contains("8K", StringComparison.OrdinalIgnoreCase));

    public BatteryReading? Read(HidDeviceInfo info)
    {
        using var channel = HidChannel.Open(info);
        if (channel is null) return null;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var poll = new byte[64];
            poll[0] = 0xF7;
            channel.SetFeature(0, poll);
            Wait.Ms(40);
            if (channel.GetFeature(0, 64) is { } frame && Parse(frame) is { } reading) return reading;
            Wait.Ms(150);
        }
        return null;
    }

    /// <summary><c>00 00 &lt;pct&gt; b3 b4 b5 b6</c>. Un 0 significa "sin dato todavía", no 0 %.</summary>
    public static BatteryReading? Parse(byte[] frame) =>
        frame.Length >= 7 && frame[0] == 0 && frame[1] == 0 && frame[2] is >= 1 and <= 100
            ? new BatteryReading(frame[2])
            : null;
}

/// <summary>AJAZZ AJ159 con receptor Compx (<c>248A:5B2F</c>) o por cable (<c>248A:5B2E</c>). Feature report <c>0x0C</c> de 33 bytes.</summary>
public sealed class AjazzCompxDriver : IBatteryDriver
{
    public string Id => "ajazz-compx";
    public string DisplayName => "AJAZZ AJ159 (Compx receiver)";
    public string Brand => "AJAZZ";
    public DriverStatus Status => DriverStatus.Experimental;

    public const byte ReportId = 0x0C;
    public const int ReportLength = 33;

    public bool Matches(HidDeviceInfo info) =>
        info.VendorId == 0x248A && info.ProductId is 0x5B2F or 0x5B2E && info.MaxFeatureReportSize >= ReportLength - 1;

    public BatteryReading? Read(HidDeviceInfo info)
    {
        using var channel = HidChannel.Open(info);
        if (channel is null) return null;
        foreach (var seq in new[] { (byte)Random.Shared.Next(1, 128), (byte)Random.Shared.Next(128, 256) })
        {
            var request = new byte[ReportLength];
            request[0] = ReportId;
            request[1] = 0x01;
            request[2] = 0x20;
            request[4] = seq;
            if (!channel.SetFeature(ReportId, request)) return null;
            for (var i = 0; i < 5; i++)
            {
                Wait.Ms(60);
                if (channel.GetFeature(ReportId, ReportLength) is { } rx && Parse(rx) is { } reading) return reading;
            }
        }
        return null;
    }

    public static BatteryReading? Parse(byte[] rx) =>
        rx.Length > 0x13 && rx[0] == ReportId && rx[2] == 0x20 && rx[6] != 0 && rx[0x12] is >= 1 and <= 100
            ? new BatteryReading(rx[0x12], rx[0x13] == 1)
            : null;
}

/// <summary>AJAZZ AJ159P / AJ159 Pro con receptor XCTECH (<c>249A:5C2F</c>).</summary>
public sealed class AjazzXctechDriver : IBatteryDriver
{
    public string Id => "ajazz-xctech";
    public string DisplayName => "AJAZZ AJ159P (XCTECH receiver)";
    public string Brand => "AJAZZ";
    public DriverStatus Status => DriverStatus.Experimental;

    public const byte QueryDeviceInfo = 0x10;

    public bool Matches(HidDeviceInfo info) =>
        info.VendorId == 0x249A && info.ProductId == 0x5C2F && info.IsVendorDefined && info.MaxOutputReportSize >= 32;

    public BatteryReading? Read(HidDeviceInfo info)
    {
        using var channel = HidChannel.Open(info);
        if (channel is null) return null;
        return channel.Listen(TimeSpan.FromSeconds(1.5), () =>
        {
            var query = new byte[32];
            query[0] = QueryDeviceInfo;
            channel.SetOutput(0, query);
        }, Parse);
    }

    public static BatteryReading? Parse(byte[] raw)
    {
        var frame = raw.Length == 33 && raw[0] == 0 ? raw[1..] : raw;
        if (frame.Length >= 14 && frame[0] == QueryDeviceInfo && frame[2] == 0x01 && frame[13] is >= 1 and <= 100)
        {
            var model = System.Text.Encoding.ASCII.GetString(frame, 4, 4).Trim('\0', ' ');
            return new BatteryReading(frame[13], null, model.Length > 0 ? $"AJAZZ {model}" : null);
        }
        if (frame.Length >= 3 && frame[0] == 0xC0 && frame[1] != 0 && frame[2] is >= 1 and <= 100)
            return new BatteryReading(frame[2]);
        return null;
    }
}

/// <summary>Attack Shark con receptor Xenta (<c>1D57:FA60</c>, <c>FA65</c>, <c>2015</c>). Protocolo pasivo en la página <c>0x000A</c>.</summary>
public sealed class AttackSharkDriver : IBatteryDriver
{
    public string Id => "attack-shark-xenta";
    public string DisplayName => "Attack Shark (Xenta receiver)";
    public string Brand => "Attack Shark";
    public DriverStatus Status => DriverStatus.Experimental;

    /// <summary>Receptores 2.4 GHz (FA60, FA62, FA65) y el mouse por cable (FA55 X11, 2126 X8 Pro, 2155,
    /// 2015 IO Nova SE), igual que en macOS.</summary>
    public static readonly HashSet<int> ProductIds = [0xFA60, 0xFA62, 0xFA65, 0xFA55, 0x2126, 0x2155, 0x2015];
    public static readonly HashSet<byte> BatteryFrames = [0x40, 0x41, 0x43];

    /// <summary>Código de modelo (byte 1 del frame) → nombre. Tabla de BatteryTray y BrimDeck.</summary>
    public static readonly Dictionary<byte, string> ModelNames = new()
    {
        [0x01] = "Attack Shark X3 Pro", [0x02] = "Attack Shark X8 SE", [0x04] = "Attack Shark G3",
        [0x06] = "Attack Shark X8 Plus", [0x07] = "Attack Shark X11 SE", [0x08] = "Attack Shark X8 Pro",
        [0x0E] = "Attack Shark G3 Pro", [0x10] = "Attack Shark X6 / R1", [0x24] = "Attack Shark V6",
        [0x47] = "IO Nova SE", [0x4D] = "Attack Shark X3", [0x4E] = "Attack Shark X3 Max",
        [0x55] = "Attack Shark X11", [0x85] = "Attack Shark X6", [0xB1] = "Attack Shark X1",
        [0xBE] = "Attack Shark X11 Pro", [0xE5] = "Attack Shark V3 Pro", [0xE8] = "Attack Shark X11 SE",
        [0xEA] = "Attack Shark V3",
    };

    /// <summary>Modelos verificados en hardware real, por (receptor, código de modelo).
    /// 1D57:FA60 + 0x06 = Attack Shark X8 Plus, verificado por @FCollante (issue #1).</summary>
    public static readonly HashSet<(int ProductId, byte Model)> VerifiedModels = [(0xFA60, 0x06)];

    public bool Matches(HidDeviceInfo info) =>
        info.VendorId == 0x1D57 && ProductIds.Contains(info.ProductId)
        && (info.UsagePage == 0x000A || (info.ProductId == 0xFA65 && info.UsagePage == 0xFF00 && info.Usage == 0x0001));

    public BatteryReading? Read(HidDeviceInfo info)
    {
        using var channel = HidChannel.Open(info);
        if (channel is null) return null;
        var frames = new List<BatteryReading>();
        var confirmed = channel.Listen(TimeSpan.FromSeconds(5.5), null, raw =>
        {
            if (Parse(raw, info.ProductId) is not { } reading) return null;
            frames.Add(reading);
            return frames.Count >= 2 && frames[^2] == reading ? reading : null;
        });
        if (confirmed is not null) return confirmed;
        if (frames.Count == 0) return null;
        var last = frames[^1];
        if (frames.Count == 1 && last.Percent == 100 && last.Charging == false) return null;
        return last;
    }

    public static BatteryReading? Parse(byte[] r, int productId)
    {
        if (r.Length < 5 || r[0] != 0x03 || !BatteryFrames.Contains(r[2]) || r[3] > 0x03 || r[4] > 100) return null;
        var model = r[1];
        int percent = r[4];
        if (productId == 0xFA60 && model == 0x10 && percent <= 10) percent *= 10;
        if (percent <= 0) return null;
        return new BatteryReading(percent, r[3] == 0x03, ModelNames.GetValueOrDefault(model),
                                  VerifiedModels.Contains((productId, model)));
    }
}
