using Cheddar.Core;
using Cheddar.Core.Drivers;
using Cheddar.Core.Hid;
using Cheddar.Core.Measurement;
using Cheddar.Core.Updates;
using Xunit;

namespace Cheddar.Windows.Tests;

// Mismos frames de ejemplo que Tests/DriverTests.swift (macOS), más las conversiones propias de Windows.

public class ReportCodecTests
{
    [Fact]
    public void AjazzWindowsBufferHasPercentAtIndex3_AndParserReadsIt()
    {
        // HidD_GetFeature en Windows (65 bytes): byte 0 = report ID 0x00, luego el frame de macOS.
        var windows = new byte[65];
        windows[3] = 0x64; windows[4] = 1; windows[5] = 1; windows[6] = 1; windows[7] = 2;
        Assert.Equal(0x64, windows[3]);
        var frame = ReportCodec.FeatureFromWindows(0, windows);
        Assert.Equal(64, frame.Length);
        Assert.Equal(100, AjazzSonix8KDriver.Parse(frame)?.Percent);
    }

    [Fact]
    public void ToWindowsPrependsZeroIdForUnnumberedReports()
    {
        var poll = new byte[64];
        poll[0] = 0xF7;
        var buffer = ReportCodec.ToWindows(0, poll, 65);
        Assert.Equal(65, buffer.Length);
        Assert.Equal(0x00, buffer[0]);
        Assert.Equal(0xF7, buffer[1]);
    }

    [Fact]
    public void ToWindowsKeepsIdForNumberedReportsAndPads()
    {
        var request = CompxDriver.MakeRequest(0x04);
        var buffer = ReportCodec.ToWindows(0x08, request, 20);
        Assert.Equal(20, buffer.Length);
        Assert.Equal(request, buffer[..17]);
        Assert.All(buffer[17..], b => Assert.Equal(0, b));
    }

    [Fact]
    public void ToWindowsTruncatesToCapsLength()
    {
        var buffer = ReportCodec.ToWindows(0, new byte[90], 65);
        Assert.Equal(65, buffer.Length);
    }

    [Fact]
    public void FeatureWithIdIsReturnedAsIs()
    {
        var raw = new byte[] { 0x0C, 1, 0x20 };
        Assert.Equal(raw, ReportCodec.FeatureFromWindows(0x0C, raw));
    }

    [Fact]
    public void InputStripsZeroIdOnlyWhenDeviceHasNoIds()
    {
        var raw = new byte[] { 0x00, 0x41, 0x00, 0x81 };
        Assert.Equal(new byte[] { 0x41, 0x00, 0x81 }, ReportCodec.InputFromWindows(raw, usesReportIds: false));
        Assert.Equal(raw, ReportCodec.InputFromWindows(raw, usesReportIds: true));
    }

    [Fact]
    public void CollectionSuffixIsRemovedFromPaths()
    {
        var a = HidEnumerator.NormalizePath(@"\\?\hid#vid_3151&pid_402d&mi_02&col01#8&1a2b&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}");
        var b = HidEnumerator.NormalizePath(@"\\?\hid#vid_3151&pid_402d&mi_02&col02#8&1a2b&0&0001#{4d1e55b2-f16f-11cf-88cb-001111000030}");
        Assert.DoesNotContain("&col", a);
        Assert.DoesNotContain("&mi", a);
        Assert.Equal(a[..30], b[..30]);
    }
}

public class DriverParserTests
{
    [Fact]
    public void AjazzSonix8K()
    {
        Assert.Equal(100, AjazzSonix8KDriver.Parse([0, 0, 0x64, 1, 1, 1, 2])?.Percent);
        Assert.Null(AjazzSonix8KDriver.Parse([0, 0, 0, 0, 0, 0, 0]));
        Assert.Null(AjazzSonix8KDriver.Parse([0x05, 0xAD, 0x04, 0, 0, 0, 0]));
    }

    [Fact]
    public void AjazzSonix8KMatchesTheRealReceiver()
    {
        var info = Info(0x3151, 0x402D, 0xFFFF, 0x02, feature: 65);
        Assert.True(new AjazzSonix8KDriver().Matches(info));
        Assert.False(new AjazzSonix8KDriver().Matches(info with { Usage = 0x01 }));
        Assert.Equal("AJAZZ AJ159 Pro", new AjazzSonix8KDriver().ModelName(info));
    }

    [Fact]
    public void AjazzCompx()
    {
        var compx = new byte[33];
        compx[0] = 0x0C; compx[2] = 0x20; compx[6] = 0x10; compx[0x12] = 57; compx[0x13] = 1;
        Assert.Equal(new BatteryReading(57, true), AjazzCompxDriver.Parse(compx));
        compx[6] = 0;
        Assert.Null(AjazzCompxDriver.Parse(compx));
    }

    [Fact]
    public void AjazzXctech()
    {
        var info = new byte[32];
        info[0] = 0x10; info[2] = 0x01; info[3] = 0x0A; info[4] = 0x4D; info[5] = 0x36; info[6] = 0x32; info[7] = 0x30; info[13] = 96;
        var x = AjazzXctechDriver.Parse(info);
        Assert.Equal(96, x?.Percent);
        Assert.Equal("AJAZZ M620", x?.DeviceName);
        Assert.Equal(87, AjazzXctechDriver.Parse([0xC0, 0x01, 87, 0])?.Percent);
        Assert.Null(AjazzXctechDriver.Parse([0xC0, 0x00, 50]));
    }

    [Fact]
    public void AttackShark()
    {
        Assert.Equal(new BatteryReading(72, false, "Attack Shark X11"), AttackSharkDriver.Parse([3, 0x55, 0x40, 1, 72], 0xFA60));
        Assert.Equal(90, AttackSharkDriver.Parse([3, 0x10, 0x40, 1, 9], 0xFA60)?.Percent);
        Assert.Null(AttackSharkDriver.Parse([3, 0x55, 0x01, 0, 0], 0xFA60));
        Assert.Equal(30, AttackSharkDriver.Parse([3, 0x06, 0x43, 1, 30], 0xFA60)?.Percent);
    }

    [Fact]
    public void AttackSharkX8PlusVerifiedAndNamedFirst()
    {
        // Issue #1 (@FCollante): Attack Shark X8 Plus, receptor Xenta 1D57:FA60, código de modelo 0x06.
        var reading = AttackSharkDriver.Parse([0x03, 0x06, 0x40, 0x01, 0x64], 0xFA60);
        Assert.Equal(new BatteryReading(100, false, "Attack Shark X8 Plus", Verified: true), reading);
        Assert.False(AttackSharkDriver.Parse([3, 0x08, 0x40, 1, 0x41], 0xFA65)!.Verified);
        Assert.False(AttackSharkDriver.Parse([3, 0x06, 0x40, 1, 0x50], 0xFA65)!.Verified);
        Assert.True(new AttackSharkDriver().Matches(new HidDeviceInfo { Path = "t", VendorId = 0x1D57, ProductId = 0xFA62, UsagePage = 0x000A, Usage = 0 }));

        var mouse = new DetectedMouse
        {
            Id = "x8", Name = "2.4G Wireless Device", Brand = "Attack Shark", DriverId = "attack-shark-xenta",
            Status = DriverStatus.Experimental, Identifier = "1D57:FA60",
            Info = new HidDeviceInfo { Path = "t", VendorId = 0x1D57, ProductId = 0xFA60, UsagePage = 0x000A, Usage = 0, Product = "2.4G Wireless Device" },
            Reader = () => null,
        };
        Assert.Equal("[Verified] Attack Shark X8 Plus (Attack Shark, 1D57:FA60): 100% · receiver: 2.4G Wireless Device",
                     mouse.CliLine(reading!));
        var state = new MouseState { ModelName = reading!.DeviceName, Verified = reading.Verified };
        Assert.Equal("Attack Shark X8 Plus", mouse.DisplayName(state));
        Assert.Equal(DriverStatus.Verified, mouse.EffectiveStatus(state));
        Assert.Equal("2.4G Wireless Device", mouse.DisplayName(null));
        Assert.Equal(DriverStatus.Experimental, mouse.EffectiveStatus(null));
    }

    [Theory]
    [InlineData(4200, 100)]
    [InlineData(3800, 50)]
    [InlineData(3400, 0)]
    public void LogitechVoltageCurve(int millivolts, int percent) =>
        Assert.Equal(percent, LogitechHidppDriver.PercentFromMillivolts(millivolts));

    [Fact]
    public void RazerReportStructureAndCrc()
    {
        var r = RazerDriver.MakeReport(0x1F, 0x07, 0x80, 0x02);
        Assert.Equal(90, r.Length);
        Assert.Equal(0x1F, r[1]);
        Assert.Equal(0x07, r[6]);
        Assert.Equal(0x80, r[7]);
        byte crc = 0;
        for (var i = 2; i < 88; i++) crc ^= r[i];
        Assert.Equal(crc, r[88]);
    }

    [Fact]
    public void SteelSeries()
    {
        Assert.Equal(new BatteryReading(15, false), SteelSeriesDriver.ParseAerox([0xD2, 0x04], 0xD2));
        Assert.Equal(new BatteryReading(100, true), SteelSeriesDriver.ParseAerox([0x92, 0x95], 0x92));
        Assert.Equal(50, SteelSeriesDriver.ParseAerox([0x00, 0xD2, 0x0B], 0xD2)?.Percent);
        Assert.Null(SteelSeriesDriver.ParseAerox([0xD2, 0x00], 0xD2));
        Assert.Null(SteelSeriesDriver.ParseAerox([0x92, 0x05], 0xD2));
        Assert.Equal(new BatteryReading(50, true), SteelSeriesDriver.ParseRival([50, 0, 1]));
        Assert.Equal(new BatteryReading(70, false), SteelSeriesDriver.ParseRival([0xAA, 70, 0, 0]));
        Assert.Null(SteelSeriesDriver.ParseRival([50, 0, 7]));
        Assert.Equal("SteelSeries Aerox 3 Wireless", SteelSeriesDriver.Models[0x1838].Name);
    }

    [Fact]
    public void HyperX()
    {
        byte[] haste = [0x51, 0, 0, 0x09, 0x4E, 0x00, 0x0A, 0x1B, 0x00, 0x92, 0x0F, 0x02, 0x04];
        Assert.Equal(new BatteryReading(78, false), HyperXDriver.ParseHaste(haste));
        Assert.Null(HyperXDriver.ParseHaste([0x51, 0, 0, 0x02, 0xEC, 0xAC]));
        Assert.Equal(new BatteryReading(85, true), HyperXDriver.ParseNgenuity([0x51, 0x02, 85, 1]));
        Assert.Null(HyperXDriver.ParseNgenuity([0x51, 0x02, 85, 0xFF])?.Charging);
        Assert.True(HyperXDriver.Models.ContainsKey(0x028E) && HyperXDriver.Models.ContainsKey(0x0F98));
    }

    [Fact]
    public void Sinowealth()
    {
        Assert.Equal(new BatteryReading(41, false), SinowealthDriver.Parse([0xA1, 0, 2, 2, 0, 0x83, 0, 41]));
        Assert.True(SinowealthDriver.Parse([0, 0xA1, 0, 2, 2, 0, 0x83, 1, 36])?.Charging);
        Assert.Null(SinowealthDriver.Parse([0xA4, 0, 2, 2, 0, 0x83, 0, 50]));
        Assert.Null(SinowealthDriver.Parse([0xA1, 0, 2, 8, 2, 0, 1, 0xFF]));
        Assert.Equal("Glorious Model O Wireless", SinowealthDriver.Glorious.Models[0x2022]);
        Assert.Equal("LAMZU Maya X", SinowealthDriver.LamzuMayaX.Models[0x001E]);
    }

    [Fact]
    public void Compx()
    {
        var request = CompxDriver.MakeRequest(0x04);
        Assert.Equal(17, request.Length);
        Assert.Equal(0x08, request[0]);
        Assert.Equal(0x04, request[1]);
        Assert.Equal(0x49, request[16]);
        byte[] pulsarId = [0x10, 0, 0, 0, 0x03, 0x57, 0x1A, 0xE4, 0, 0, 0, 0, 0, 0, 0];
        Assert.Equal(0xE5, CompxDriver.Checksum(pulsarId));
        var reply = new List<byte> { 0x04, 0, 0, 0, 0x02, 0x5F, 0x01, 0x10, 0x3B, 0, 0, 0, 0, 0, 0 };
        reply.Add(CompxDriver.Checksum(reply.ToArray()));
        Assert.Equal(new BatteryReading(95, true), CompxDriver.Parse([0x08, .. reply]));
        var bad = reply.ToArray();
        bad[15]++;
        Assert.Null(CompxDriver.Parse([0x08, .. bad]));
        Assert.True(CompxDriver.Vxe.Models.ContainsKey(CompxDriver.Key(0x3554, 0xF58A)));
        Assert.True(CompxDriver.Pulsar.Models.ContainsKey(CompxDriver.Key(0x3710, 0x5406)));
    }

    [Fact]
    public void Ninjutso()
    {
        Assert.Equal((byte)80, NinjutsoDriver.ParseValue([6, 0x12, 0, 0, 1, 0, 1, 0, 80], 0x12));
        Assert.Null(NinjutsoDriver.ParseValue([6, 0x11, 0, 0, 1, 0, 1, 0, 1], 0x12));
    }

    [Fact]
    public void Darmoshark()
    {
        Assert.Equal(30, DarmosharkDriver.MakeRequest(false)[63]);
        var rx = DarmosharkDriver.MakeRequest(true);
        Assert.Equal(0x41, rx[0]);
        Assert.Equal(0xA1, rx.Sum(b => (int)b) % 256);
        var dms = new byte[64];
        dms[0] = 0x41; dms[3] = 1; dms[6] = 63;
        Assert.Equal(63, DarmosharkDriver.Parse(dms)?.Percent);
        dms[6] = 0x15; dms[7] = 0x19; dms[11] = 63;
        Assert.Equal(63, DarmosharkDriver.Parse(dms)?.Percent);
    }

    [Fact]
    public void BluetoothBatteryProperty()
    {
        // DEVPKEY_Bluetooth_Battery: DEVPROP_TYPE_BYTE (0x03) con un valor 0…100.
        Assert.Equal(64, BluetoothBatteryDriver.ParseProperty(0x03, [64, 0, 0, 0], 1));
        Assert.Null(BluetoothBatteryDriver.ParseProperty(0x03, [0xFF, 0, 0, 0], 1));
        Assert.Null(BluetoothBatteryDriver.ParseProperty(0x07, [64, 0, 0, 0], 4));
        Assert.Null(BluetoothBatteryDriver.ParseProperty(0x03, [64, 0, 0, 0], 0));
    }

    [Fact]
    public void BluetoothDriverOnlyMatchesBluetoothMice()
    {
        var usbMouse = Info(0x3151, 0x402D, 0x01, 0x02) with { Transport = "USB" };
        Assert.False(new BluetoothBatteryDriver().Matches(usbMouse));
    }

    [Fact]
    public void RegistryPrefersFirstMatchAndHidesExperimental()
    {
        var sonix = Info(0x3151, 0x402D, 0xFFFF, 0x02, feature: 65);
        Assert.Equal("ajazz-sonix-8k", DriverRegistry.DriverFor(sonix, includeExperimental: false)?.Id);
        var compx = Info(0x3554, 0xF58A, 0xFF02, 0x02, output: 17);
        Assert.Null(DriverRegistry.DriverFor(compx, includeExperimental: false));
        Assert.Equal("VXE / ATK", DriverRegistry.DriverFor(compx, includeExperimental: true)?.Brand);
    }

    internal static HidDeviceInfo Info(int vid, int pid, int page, int usage, int input = 0, int output = 0, int feature = 0) => new()
    {
        Path = $@"\\?\hid#vid_{vid:x4}&pid_{pid:x4}#test",
        VendorId = vid,
        ProductId = pid,
        UsagePage = page,
        Usage = usage,
        MaxInputReportSize = input,
        MaxOutputReportSize = output,
        MaxFeatureReportSize = feature,
    };
}

public class MeasurementTests
{
    [Fact]
    public void Dpi()
    {
        var dpi = DpiMath.Dpi(3150, 10, DistanceUnit.Centimeters);
        Assert.NotNull(dpi);
        Assert.InRange(dpi!.Value, 800.0, 800.2);
        Assert.Equal(800, DpiMath.Rounded(dpi.Value));
        Assert.Equal(1600.0, DpiMath.Dpi(6400, 4, DistanceUnit.Inches)!.Value);
        Assert.Equal(1600, DpiMath.Rounded(1624));
        Assert.Equal(1650, DpiMath.Rounded(1626));
        Assert.Equal(3150, DpiMath.DominantCounts(-3150, 120));
        Assert.Null(DpiMath.Dpi(0, 10, DistanceUnit.Centimeters));
        Assert.Null(DpiMath.Dpi(100, 0, DistanceUnit.Centimeters));
        Assert.Equal(800.0, DpiMath.Average([790, 800, 810])!.Value);
        Assert.True(DpiMath.Spread([780, 800, 820]) > 0.049);
    }

    [Fact]
    public void Polling()
    {
        var thousand = Enumerable.Range(0, 3000).Select(i => i / 1000.0).ToList();
        var result = PollingMath.Analyze(thousand);
        Assert.Equal(1000, result?.Nearest);
        Assert.InRange(result!.Average, 999, 1001);
        var jittery = Enumerable.Range(0, 1200).Select(i => i / 500.0 + (i % 2 == 0 ? 0.0003 : 0)).ToList();
        Assert.Equal(500, PollingMath.Analyze(jittery)?.Nearest);
        Assert.Null(PollingMath.Analyze([0, 0.1]));
        Assert.Equal(8000, PollingMath.NearestStandard(7400));
        Assert.Equal(125, PollingMath.NearestStandard(130));
    }

    [Theory]
    [InlineData(@"\\?\HID#VID_3151&PID_402D&MI_00#8&abc", 0x3151, 0x402D)]
    [InlineData(@"\\?\HID#{00001124-0000-1000-8000-00805f9b34fb}_VID&0002046d_PID&b023#9&x", 0, 0)]
    public void RawInputVidPid(string path, int vid, int pid) =>
        Assert.Equal((vid, pid), RawMouseMonitor.ParseVidPid(path));
}

public class UpdateTests
{
    [Theory]
    [InlineData("1.10.0", "1.9.0", true)]
    [InlineData("v1.2.0", "1.1.0", true)]
    [InlineData("1.1.0", "1.1.0", false)]
    [InlineData("1.1.0", "1.1.0-beta", true)]
    [InlineData("1.1.0-beta", "1.1.0", false)]
    [InlineData("1.1.0-beta.2", "1.1.0-beta.1", true)]
    [InlineData("1.1.0-rc", "1.1.0-beta", true)]
    [InlineData("1.0.9", "1.1.0-beta", false)]
    [InlineData("2", "1.9.9", true)]
    public void SemverOrdering(string candidate, string current, bool newer) =>
        Assert.Equal(newer, UpdateChecker.IsNewer(SemVersion.Parse(candidate)!.Value, SemVersion.Parse(current)!.Value));

    [Fact]
    public void InvalidVersionsAreRejected()
    {
        Assert.Null(SemVersion.Parse(""));
        Assert.Null(SemVersion.Parse("latest"));
        Assert.Null(SemVersion.Parse("1.2.3.4"));
    }

    [Fact]
    public void MacOnlyReleaseWithSameCoreIsNotAnUpdateForTheBeta()
    {
        var beta = SemVersion.Parse("1.1.0-beta")!.Value;
        Assert.False(UpdateChecker.ShouldNotify(SemVersion.Parse("1.1.0")!.Value, hasWindowsAsset: false, beta));
        Assert.True(UpdateChecker.ShouldNotify(SemVersion.Parse("1.1.0")!.Value, hasWindowsAsset: true, beta));
        Assert.True(UpdateChecker.ShouldNotify(SemVersion.Parse("1.2.0")!.Value, hasWindowsAsset: false, beta));
    }

    [Fact]
    public void ParsesGitHubReleaseJson()
    {
        const string json = """
            {"tag_name":"v1.2.0","name":"Cheddar 1.2.0","body":"- Novedad","html_url":"https://github.com/Wachitugo/cheddar/releases/tag/v1.2.0",
             "draft":false,"prerelease":false,
             "assets":[{"name":"Cheddar.dmg","browser_download_url":"https://x/Cheddar.dmg"},
                       {"name":"Cheddar-Windows.zip","browser_download_url":"https://x/Cheddar-Windows.zip"}]}
            """;
        var release = UpdateChecker.ParseRelease(json);
        Assert.NotNull(release);
        Assert.Equal("1.2.0", release!.Version.ToString());
        Assert.Equal("https://x/Cheddar-Windows.zip", release.DownloadUrl);
        Assert.Equal("- Novedad", release.Notes);
    }

    [Fact]
    public void MissingWindowsAssetFallsBackToHtmlUrl()
    {
        const string json = """{"tag_name":"v1.1.0","html_url":"https://h","draft":false,"prerelease":false,"assets":[]}""";
        var release = UpdateChecker.ParseRelease(json);
        Assert.Null(release?.DownloadUrl);
        Assert.Equal("https://h", release?.HtmlUrl);
    }

    [Theory]
    [InlineData("""{"tag_name":"v9.0.0","draft":true,"prerelease":false}""")]
    [InlineData("""{"tag_name":"v9.0.0","draft":false,"prerelease":true}""")]
    public void DraftsAndPrereleasesAreIgnored(string json) => Assert.Null(UpdateChecker.ParseRelease(json));

public class ReleaseAssetTests
{
    private static readonly (string, string)[] All =
    {
        ("Cheddar.dmg", "https://x/Cheddar.dmg"),
        ("Cheddar-Windows.zip", "https://x/zip"),
        ("Cheddar-Windows-arm64.zip", "https://x/zip-arm64"),
        ("Cheddar-Setup.exe", "https://x/setup"),
        ("Cheddar-Setup-arm64.exe", "https://x/setup-arm64"),
    };

    [Theory]
    [InlineData(Distribution.Installer, false, "https://x/setup")]
    [InlineData(Distribution.Installer, true, "https://x/setup-arm64")]
    [InlineData(Distribution.Portable, false, "https://x/zip")]
    [InlineData(Distribution.Portable, true, "https://x/zip-arm64")]
    public void PicksTheAssetForTheDistributionAndArchitecture(Distribution distribution, bool arm64, string expected) =>
        Assert.Equal(expected, ReleaseAssets.Choose(All, distribution, arm64));

    [Fact]
    public void InstalledCopyFallsBackToTheZipWhenThereIsNoInstaller()
    {
        var onlyZips = new[] { ("Cheddar-Windows.zip", "https://x/zip"), ("Cheddar-Windows-arm64.zip", "https://x/zip-arm64") };
        Assert.Equal("https://x/zip", ReleaseAssets.Choose(onlyZips, Distribution.Installer, arm64: false));
        Assert.Equal("https://x/zip-arm64", ReleaseAssets.Choose(onlyZips, Distribution.Installer, arm64: true));
    }

    [Fact]
    public void Arm64FallsBackToX64AssetsAndMacOnlyReleasesHaveNone()
    {
        var x64Only = new[] { ("Cheddar-Setup.exe", "https://x/setup") };
        Assert.Equal("https://x/setup", ReleaseAssets.Choose(x64Only, Distribution.Portable, arm64: true));
        Assert.Null(ReleaseAssets.Choose(new[] { ("Cheddar.dmg", "https://x/dmg") }, Distribution.Installer, arm64: false));
    }

    [Theory]
    [InlineData(@"C:\Users\a\AppData\Local\Programs\Cheddar\Cheddar.exe", @"C:\Users\a\AppData\Local\Programs\Cheddar", Distribution.Installer)]
    [InlineData(@"C:\Users\a\AppData\Local\Programs\Cheddar\Cheddar.exe", @"c:\users\a\appdata\local\programs\cheddar\", Distribution.Installer)]
    [InlineData(@"C:\Users\a\Downloads\Cheddar-Windows\Cheddar.exe", @"C:\Users\a\AppData\Local\Programs\Cheddar", Distribution.Portable)]
    [InlineData(@"C:\Users\a\Downloads\Cheddar.exe", null, Distribution.Portable)]
    public void DetectsAnInstalledCopy(string processPath, string? installDir, Distribution expected) =>
        Assert.Equal(expected, ReleaseAssets.Detect(processPath, installDir));

    [Fact]
    public void ParseReleaseUsesTheInstallerForInstalledCopies()
    {
        const string json = """
            {"tag_name":"v1.2.1","html_url":"https://h","draft":false,"prerelease":false,
             "assets":[{"name":"Cheddar-Windows.zip","browser_download_url":"https://x/zip"},
                       {"name":"Cheddar-Setup.exe","browser_download_url":"https://x/setup"}]}
            """;
        Assert.Equal("https://x/setup", UpdateChecker.ParseRelease(json, Distribution.Installer, arm64: false)?.DownloadUrl);
        Assert.Equal("https://x/zip", UpdateChecker.ParseRelease(json, Distribution.Portable, arm64: false)?.DownloadUrl);
    }
}
}
