using System.Drawing;
using Cheddar.Core.Display;
using Xunit;

namespace Cheddar.Windows.Tests;

public class TaskbarTests
{
    [Theory]
    [InlineData(null, BatteryBand.Unknown)]
    [InlineData(0, BatteryBand.Low)]
    [InlineData(15, BatteryBand.Low)]
    [InlineData(16, BatteryBand.Medium)]
    [InlineData(30, BatteryBand.Medium)]
    [InlineData(31, BatteryBand.High)]
    [InlineData(100, BatteryBand.High)]
    public void BandUsesThresholdAndTwiceTheThreshold(int? percent, BatteryBand expected) =>
        Assert.Equal(expected, TaskbarLogic.Band(percent, 15));

    [Theory]
    [InlineData(82, TaskbarProgressState.Normal, 82)]
    [InlineData(25, TaskbarProgressState.Paused, 25)]
    [InlineData(10, TaskbarProgressState.Error, 10)]
    [InlineData(0, TaskbarProgressState.Error, 3)]
    [InlineData(120, TaskbarProgressState.Normal, 100)]
    public void ProgressMapsBandToTaskbarState(int percent, TaskbarProgressState state, int value)
    {
        var progress = TaskbarLogic.Progress(percent, 15);
        Assert.Equal(state, progress.State);
        Assert.Equal(value, progress.Value);
    }

    [Fact]
    public void ProgressWithoutReadingIsCleared() =>
        Assert.Equal((TaskbarProgressState.None, 0), TaskbarLogic.Progress(null, 15));

    [Fact]
    public void ProgressStateValuesMatchTbpflag()
    {
        Assert.Equal(0, (int)TaskbarProgressState.None);
        Assert.Equal(2, (int)TaskbarProgressState.Normal);
        Assert.Equal(4, (int)TaskbarProgressState.Error);
        Assert.Equal(8, (int)TaskbarProgressState.Paused);
    }

    [Theory]
    [InlineData(100, "100")]
    [InlineData(7, "7")]
    [InlineData(-3, "0")]
    [InlineData(150, "100")]
    public void IconTextIsClampedAndNeverUsesPlus(int percent, string expected) =>
        Assert.Equal(expected, TaskbarLogic.IconText(percent));

    [Theory]
    [InlineData(96, 16)]
    [InlineData(120, 20)]
    [InlineData(144, 24)]
    [InlineData(192, 32)]
    [InlineData(0, 16)]
    public void IconSizeFollowsDpi(int dpi, int size) => Assert.Equal(size, TaskbarLogic.IconSizeForDpi(dpi));

    private static readonly Rectangle Screen1080 = new(0, 0, 1920, 1080);

    [Fact]
    public void InferEdgeForTheFourOrientations()
    {
        Assert.Equal(TaskbarEdge.Bottom, TaskbarLogic.InferEdge(new Rectangle(0, 1032, 1920, 48), Screen1080));
        Assert.Equal(TaskbarEdge.Top, TaskbarLogic.InferEdge(new Rectangle(0, 0, 1920, 48), Screen1080));
        Assert.Equal(TaskbarEdge.Left, TaskbarLogic.InferEdge(new Rectangle(0, 0, 62, 1080), Screen1080));
        Assert.Equal(TaskbarEdge.Right, TaskbarLogic.InferEdge(new Rectangle(1858, 0, 62, 1080), Screen1080));
    }

    [Fact]
    public void EdgeValuesMatchAbe()
    {
        Assert.Equal(0, (int)TaskbarEdge.Left);
        Assert.Equal(1, (int)TaskbarEdge.Top);
        Assert.Equal(2, (int)TaskbarEdge.Right);
        Assert.Equal(3, (int)TaskbarEdge.Bottom);
    }

    private static readonly Rectangle Bar = new(0, 1032, 1920, 48);
    private static readonly Size Small = new(60, 28);

    [Theory]
    [InlineData(96, 12f, 16)]
    [InlineData(120, 15f, 20)]
    [InlineData(144, 18f, 24)]
    public void WidgetTextIsTheClockSizeAtEachScale(int dpi, float fontPixels, int icon)
    {
        // 9 pt like the taskbar clock, scaled once by the taskbar's DPI (not by the system DPI again).
        Assert.Equal(fontPixels, TaskbarLogic.WidgetFontPixels(dpi));
        Assert.Equal(icon, TaskbarLogic.WidgetIconPixels(dpi));
    }

    [Theory]
    [InlineData(96)]
    [InlineData(120)]
    [InlineData(144)]
    public void WidgetSizeIsContentPlusPaddingAndFitsTheBar(int dpi)
    {
        var bar = new Rectangle(0, 1080 - TaskbarLogic.Scale(48, dpi), 1920, TaskbarLogic.Scale(48, dpi));
        var text = new Size(TaskbarLogic.Scale(28, dpi), TaskbarLogic.Scale(16, dpi));
        var size = TaskbarLogic.WidgetSize(TaskbarEdge.Bottom, bar, dpi, text);
        Assert.Equal(TaskbarLogic.Scale(6, dpi) * 2 + TaskbarLogic.Scale(16, dpi) + TaskbarLogic.Scale(4, dpi) + text.Width, size.Width);
        Assert.True(size.Height <= bar.Height);
        // About as wide as "100%" next to a mouse: far smaller than the old 76 × 32 at 100 %.
        Assert.True(size.Width <= TaskbarLogic.Scale(70, dpi));
    }

    [Fact]
    public void WidgetSizeNeverExceedsAThinBar()
    {
        var thin = new Rectangle(0, 1050, 1920, 20);
        Assert.Equal(20, TaskbarLogic.WidgetSize(TaskbarEdge.Bottom, thin, 96, new Size(28, 16)).Height);
    }

    [Fact]
    public void WidgetSitsJustBeforeTheTray()
    {
        var tray = new Rectangle(1700, 1032, 220, 48);
        var r = TaskbarLogic.PlaceWidget(TaskbarEdge.Bottom, Bar, tray, [], Small, WidgetPosition.NextToTray, Rectangle.Empty, 8);
        Assert.Equal(new Rectangle(1700 - 8 - 60, 1032 + 10, 60, 28), r!.Value);
    }

    [Fact]
    public void WidgetWithoutTrayUsesTheEndOfTheBar()
    {
        var r = TaskbarLogic.PlaceWidget(TaskbarEdge.Bottom, Bar, Rectangle.Empty, [], Small, WidgetPosition.NextToTray, Rectangle.Empty, 8);
        Assert.Equal(1920 - 8 - 60, r!.Value.X);
    }

    [Fact]
    public void WidgetHidesWhenAppButtonsReachTheTray()
    {
        // Left-aligned bar full of apps: the last app button ends right before the tray.
        var tray = new Rectangle(1700, 1032, 220, 48);
        var apps = Enumerable.Range(0, 40).Select(i => new Rectangle(i * 42, 1036, 40, 40)).ToList();
        Assert.Null(TaskbarLogic.PlaceWidget(TaskbarEdge.Bottom, Bar, tray, apps, Small, WidgetPosition.NextToTray, Rectangle.Empty, 8));
    }

    [Fact]
    public void WidgetFitsWhenAppsLeaveRoomBeforeTheTray()
    {
        var tray = new Rectangle(1700, 1032, 220, 48);
        var apps = Enumerable.Range(0, 10).Select(i => new Rectangle(i * 42, 1036, 40, 40)).ToList();
        Assert.NotNull(TaskbarLogic.PlaceWidget(TaskbarEdge.Bottom, Bar, tray, apps, Small, WidgetPosition.NextToTray, Rectangle.Empty, 8));
    }

    [Fact]
    public void StartPositionOnALeftAlignedBarWouldCoverStartSoItHides()
    {
        // Windows 11 left-aligned: Start is the first button at the left edge (the user's report).
        var start = new Rectangle(12, 1036, 40, 40);
        Assert.Null(TaskbarLogic.PlaceWidget(TaskbarEdge.Bottom, Bar, Rectangle.Empty, [start], Small, WidgetPosition.StartOfTaskbar, Rectangle.Empty, 8));
    }

    [Fact]
    public void StartPositionOnACenteredBarGoesAfterTheWidgetsButton()
    {
        var widgets = new Rectangle(0, 1032, 160, 48);
        var start = new Rectangle(780, 1036, 40, 40);
        var r = TaskbarLogic.PlaceWidget(TaskbarEdge.Bottom, Bar, Rectangle.Empty, [widgets, start], Small, WidgetPosition.StartOfTaskbar, widgets, 8);
        Assert.Equal(160 + 8, r!.Value.X);
        Assert.False(r.Value.IntersectsWith(start));
    }

    [Fact]
    public void StartPositionHidesWhenCenteredAppsReachTheWidgetsButton()
    {
        var widgets = new Rectangle(0, 1032, 160, 48);
        var apps = Enumerable.Range(0, 40).Select(i => new Rectangle(170 + i * 42, 1036, 40, 40)).ToList();
        Assert.Null(TaskbarLogic.PlaceWidget(TaskbarEdge.Bottom, Bar, Rectangle.Empty, [widgets, .. apps], Small, WidgetPosition.StartOfTaskbar, widgets, 8));
    }

    [Theory]
    [InlineData(true, null, true)]   // Windows 11 default: centered
    [InlineData(true, 1, true)]
    [InlineData(true, 0, false)]     // left-aligned
    [InlineData(false, null, false)] // Windows 10
    public void StartPositionNeedsCenteredIcons(bool windows11, int? alignment, bool expected)
    {
        Assert.Equal(expected, TaskbarLogic.StartPositionAvailable(windows11, alignment));
        Assert.Equal(expected ? WidgetPosition.StartOfTaskbar : WidgetPosition.NextToTray,
            TaskbarLogic.EffectivePosition(WidgetPosition.StartOfTaskbar, expected));
    }

    [Theory]
    [InlineData(TaskbarEdge.Left, 0)]
    [InlineData(TaskbarEdge.Right, 1858)]
    public void WidgetSitsAboveTheTrayOnAVerticalTaskbar(TaskbarEdge edge, int x)
    {
        var bar = new Rectangle(x, 0, 62, 1080);
        var tray = new Rectangle(x, 900, 62, 180);
        var size = TaskbarLogic.WidgetSize(edge, bar, 96, new Size(28, 16));
        var r = TaskbarLogic.PlaceWidget(edge, bar, tray, [], size, WidgetPosition.NextToTray, Rectangle.Empty, 8);
        Assert.Equal(900 - 8 - size.Height, r!.Value.Y);
        Assert.True(bar.Contains(r.Value));
    }

    [Fact]
    public void WidgetThatDoesNotFitTheBarHides()
    {
        var bar = new Rectangle(0, 1032, 50, 48);
        var tray = new Rectangle(10, 1032, 40, 48);
        Assert.Null(TaskbarLogic.PlaceWidget(TaskbarEdge.Bottom, bar, tray, [], Small, WidgetPosition.NextToTray, Rectangle.Empty, 8));
    }

    [Fact]
    public void AutoHiddenTaskbarIsDetected()
    {
        Assert.False(TaskbarLogic.IsTaskbarHidden(new Rectangle(0, 1032, 1920, 48), Screen1080));
        Assert.True(TaskbarLogic.IsTaskbarHidden(new Rectangle(0, 1078, 1920, 48), Screen1080));
        Assert.True(TaskbarLogic.IsTaskbarHidden(Rectangle.Empty, Screen1080));
    }

    [Theory]
    [InlineData(1, false)] // not present
    [InlineData(2, false)] // busy: also reported when the desktop has the focus
    [InlineData(3, true)] // Direct3D full screen
    [InlineData(4, true)] // presentation mode
    [InlineData(5, false)] // accepts notifications
    public void FullscreenStates(int quns, bool fullscreen) => Assert.Equal(fullscreen, TaskbarLogic.IsFullscreenState(quns));

    [Theory]
    [InlineData("Progman", false)]
    [InlineData("WorkerW", false)]
    [InlineData("Shell_TrayWnd", false)]
    [InlineData("UnityWndClass", true)]
    public void FullscreenWindowIgnoresTheDesktop(string className, bool fullscreen) =>
        Assert.Equal(fullscreen, TaskbarLogic.IsFullscreenWindow(className, Screen1080, Screen1080));

    [Fact]
    public void NormalWindowIsNotFullscreen() =>
        Assert.False(TaskbarLogic.IsFullscreenWindow("Chrome_WidgetWin_1", new Rectangle(0, 0, 1920, 1032), Screen1080));

    [Fact]
    public void TaskbarDarknessFromSampledPixels()
    {
        Assert.True(TaskbarLogic.IsDarkBackground([Color.FromArgb(32, 32, 32), Color.FromArgb(28, 28, 28), Color.White], fallback: false));
        Assert.False(TaskbarLogic.IsDarkBackground([Color.FromArgb(238, 238, 238), Color.FromArgb(243, 243, 243), Color.Black], fallback: true));
        Assert.True(TaskbarLogic.IsDarkBackground([], fallback: true));
    }

    [Fact]
    public void WidgetVisibility()
    {
        Assert.True(TaskbarLogic.ShouldShowWidget(true, true, false, false));
        Assert.False(TaskbarLogic.ShouldShowWidget(false, true, false, false));
        Assert.False(TaskbarLogic.ShouldShowWidget(true, false, false, false));
        Assert.False(TaskbarLogic.ShouldShowWidget(true, true, true, false));
        Assert.False(TaskbarLogic.ShouldShowWidget(true, true, false, true));
    }

    [Fact]
    public void IconOnTheTaskbarIsVisible()
    {
        var bar = new Rectangle(0, 1032, 1920, 48);
        Assert.False(TaskbarLogic.IsIconHidden(true, new Rectangle(1750, 1044, 24, 24), bar));
    }

    [Fact]
    public void IconInTheOverflowIsHidden()
    {
        var bar = new Rectangle(0, 1032, 1920, 48);
        // Overflow flyout above the taskbar, or no rectangle at all.
        Assert.True(TaskbarLogic.IsIconHidden(true, new Rectangle(1700, 900, 24, 24), bar));
        Assert.True(TaskbarLogic.IsIconHidden(false, Rectangle.Empty, bar));
        Assert.True(TaskbarLogic.IsIconHidden(true, Rectangle.Empty, bar));
    }

    [Fact]
    public void IconReportedAtTheChevronIsHidden()
    {
        // Windows 11 (seen in CI): a hidden icon reports the ^ button, the first element of the tray.
        var bar = new Rectangle(0, 720, 1024, 48);
        var tray = new Rectangle(790, 720, 234, 48);
        Assert.True(TaskbarLogic.IsIconHidden(true, new Rectangle(790, 720, 32, 48), bar, tray));
        Assert.False(TaskbarLogic.IsIconHidden(true, new Rectangle(822, 720, 32, 48), bar, tray));
    }

    [Fact]
    public void PinGuideOnlyWhenHiddenAndNotDismissed()
    {
        Assert.True(TaskbarLogic.ShouldShowPinGuide(true, true, false));
        Assert.False(TaskbarLogic.ShouldShowPinGuide(true, true, true));
        Assert.False(TaskbarLogic.ShouldShowPinGuide(true, false, false));
        Assert.False(TaskbarLogic.ShouldShowPinGuide(false, true, false));
    }
}
