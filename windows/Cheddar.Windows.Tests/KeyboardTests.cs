using Cheddar.Core;
using Cheddar.Core.Drivers;
using Xunit;

namespace Cheddar.Windows.Tests;

// Mismos casos que Tests/KeyboardTests.swift (macOS): batería estándar, tipo de dispositivo y Keychron Link.

public class StandardBatteryTests
{
    [Fact]
    public void BatteryStrengthIsPreferred_FeatureBeforeInput()
    {
        var chosen = StandardBatteryCaps.Choose(
        [
            new(false, 3, 0x85, 0x66, 0, 100, 8),
            new(false, 4, 0x06, 0x20, 0, 100, 8),
            new(true, 5, 0x06, 0x20, 0, 100, 8),
        ]);
        Assert.NotNull(chosen);
        Assert.True(chosen!.Feature);
        Assert.Equal(5, chosen.ReportId);
    }

    [Fact]
    public void FallsBackToBatterySystem_AndIgnoresEmptyRanges()
    {
        var chosen = StandardBatteryCaps.Choose([new(false, 3, 0x06, 0x20, 0, 0, 8), new(false, 3, 0x85, 0x65, 0, 255, 8)]);
        Assert.Equal(0x65, chosen?.Usage);
        Assert.Null(StandardBatteryCaps.Choose([]));
    }

    [Theory]
    [InlineData(0, 100, 87, 87)]
    [InlineData(0, 255, 128, 50)]
    [InlineData(0, 255, 255, 100)]
    [InlineData(1, 5, 3, 50)]
    public void ScalesToPercent(int min, int max, long raw, int expected) =>
        Assert.Equal(expected, new StandardBatteryCaps(true, 1, 0x06, 0x20, min, max, 8).ToPercent(raw));

    [Fact]
    public void OutOfRangeIsRejected() => Assert.Null(new StandardBatteryCaps(true, 1, 0x06, 0x20, 0, 100, 8).ToPercent(140));

    [Fact]
    public void SignedMaximumIsFixed()
    {
        Assert.Equal(255, StandardBatteryCaps.FixLogicalMax(0, -1, 8));
        Assert.Equal(100, StandardBatteryCaps.FixLogicalMax(0, 100, 8));
    }
}

public class DeviceKindTests
{
    private static readonly (int, int)[] KeyboardOnly = [(0x01, 0x06), (0x0C, 0x01)];
    private static readonly (int, int)[] GamingReceiver = [(0x01, 0x02), (0x01, 0x06)];

    [Fact] public void KeyboardCollection() => Assert.Equal(DeviceKind.Keyboard, DeviceKinds.Infer("Keychron K2", KeyboardOnly));
    [Fact] public void GamingReceiverIsMouse() => Assert.Equal(DeviceKind.Mouse, DeviceKinds.Infer("2.4G Receiver", GamingReceiver));
    [Fact] public void NameWinsForKeyboards() => Assert.Equal(DeviceKind.Keyboard, DeviceKinds.Infer("MX Keys", GamingReceiver));
    [Fact] public void NameWinsForMice() => Assert.Equal(DeviceKind.Mouse, DeviceKinds.Infer("Magic Mouse", KeyboardOnly));
    [Fact] public void VendorOnlyIsUnknown() => Assert.Null(DeviceKinds.Infer("Receiver", [(0xFF00, 0x01)]));
}

public class KeychronLinkTests
{
    private static HidDeviceInfo Collection(int page, int usage) => new()
    {
        Path = $@"\\?\hid#vid_3434&pid_d031&col{page:x2}{usage:x2}",
        VendorId = 0x3434,
        ProductId = 0xD031,
        UsagePage = page,
        Usage = usage,
        Product = "Keychron Link",
        Transport = "USB",
        ContainerKey = @"USB\VID_3434&PID_D031\1",
    };

    [Fact]
    public void RecognizedAsKeyboard_WithHelpLink()
    {
        var found = DeviceManager.Choose([Collection(0x01, 0x06), Collection(0x0C, 0x01), Collection(0xFFC1, 0x01)], includeExperimental: true);
        var device = Assert.Single(found);
        Assert.Equal("keychron-link", device.DriverId);
        Assert.Equal(DeviceKind.Keyboard, device.Kind);
        Assert.Equal("https://github.com/Wachitugo/cheddar/issues/2", device.HelpUrl);
        Assert.StartsWith("[Needs data] Keychron (Link receiver) (Keychron, 3434:D031)", device.CliUnsupportedLine);
        Assert.Null(device.Read());
    }

    [Fact]
    public void HiddenWithoutExperimentalDrivers() =>
        Assert.Empty(DeviceManager.Choose([Collection(0x01, 0x06)], includeExperimental: false));

    [Fact]
    public void StandardBatteryNeedsAMouseOrKeyboardCollection()
    {
        // Un "power device" (UPS) con batería estándar no es un mouse ni un teclado.
        var ups = new HidDeviceInfo
        {
            Path = @"\\?\hid#vid_051d&pid_0002", VendorId = 0x051D, ProductId = 0x0002, UsagePage = 0x0C, Usage = 0x01,
            ContainerKey = "ups", StandardBattery = new StandardBatteryCaps(true, 1, 0x85, 0x66, 0, 100, 8),
        };
        Assert.Empty(DeviceManager.Choose([ups], includeExperimental: true));
        var keyboard = ups with { VendorId = 0x1234, UsagePage = 0x0C, ContainerKey = "kb" };
        var keys = keyboard with { UsagePage = 0x01, Usage = 0x06, StandardBattery = null };
        var device = Assert.Single(DeviceManager.Choose([keys, keyboard], includeExperimental: true));
        Assert.Equal("hid-standard-battery", device.DriverId);
        Assert.Equal(DeviceKind.Keyboard, device.Kind);
    }

    [Fact]
    public void KeyboardSuffixInCliLine()
    {
        var device = new DetectedMouse
        {
            Id = "x", Name = "K2", Brand = "Keychron", DriverId = "bluetooth-battery", Status = DriverStatus.Experimental,
            Identifier = "05AC:024F", Kind = DeviceKind.Keyboard, Reader = () => null,
        };
        Assert.Equal("[Experimental] K2 (Keychron, 05AC:024F): 80% · keyboard", device.CliLine(new BatteryReading(80)));
    }
}
