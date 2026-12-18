using System.Drawing;
using Cheddar.Core.Display;
using Xunit;

namespace Cheddar.Windows.Tests;

public class WidgetPlacementTests
{
    private static readonly Rectangle Bar = new(0, 1032, 1920, 48);
    private static readonly Rectangle Tray = new(1700, 1032, 220, 48);
    private static readonly Rectangle Area = new(0, 0, 1920, 1032);
    private static readonly Size Widget = new(80, 48);

    /// <summary>Centered icons: ten 40 px buttons from x = 760 to 1178.</summary>
    private static readonly List<Rectangle> Apps = Enumerable.Range(0, 10).Select(i => new Rectangle(760 + i * 42, 1036, 40, 40)).ToList();

    private static Rectangle? Place(WidgetPosition position, double fraction = 0, IReadOnlyList<Rectangle>? apps = null) =>
        WidgetPlacement.OnTaskbar(TaskbarEdge.Bottom, Bar, Tray, apps ?? Apps, Widget, position, Rectangle.Empty, 4, fraction);

    [Fact]
    public void NextToAppsGoesRightAfterTheLastButton() => Assert.Equal(1178 + 4, Place(WidgetPosition.NextToApps)!.Value.X);

    [Fact]
    public void NextToAppsWithoutKnownButtonsUsesTheTraySide() =>
        Assert.Equal(1700 - 4 - 80, Place(WidgetPosition.NextToApps, apps: [])!.Value.X);

    [Fact]
    public void DraggedPositionIsKeptWhenFree() =>
        Assert.Equal(460, Place(WidgetPosition.FreeOnTaskbar, 460.0 / (1920 - 80))!.Value.X);

    [Theory]
    [InlineData(0)]
    [InlineData(0.3)]
    [InlineData(0.45)] // over the app buttons
    [InlineData(0.5)]
    [InlineData(0.62)]
    [InlineData(1)] // over the clock
    public void DraggedPositionNeverCoversAButtonOrTheTray(double fraction)
    {
        var r = Place(WidgetPosition.FreeOnTaskbar, fraction)!.Value;
        Assert.True(Bar.Contains(r));
        Assert.False(r.IntersectsWith(Tray));
        Assert.DoesNotContain(Apps, a => a.IntersectsWith(r));
    }

    [Fact]
    public void DraggedOverTheAppsSnapsToTheClosestSide()
    {
        Assert.Equal(760 - 4 - 80, Place(WidgetPosition.FreeOnTaskbar, 780.0 / 1840)!.Value.X);
        Assert.Equal(1178 + 4, Place(WidgetPosition.FreeOnTaskbar, 1120.0 / 1840)!.Value.X);
    }

    [Theory]
    [InlineData(WidgetPosition.NextToApps)]
    [InlineData(WidgetPosition.FreeOnTaskbar)]
    public void HidesWhenTheTaskbarIsFull(WidgetPosition position)
    {
        var full = Enumerable.Range(0, 41).Select(i => new Rectangle(i * 42, 1036, 40, 40)).ToList();
        Assert.Null(Place(position, 0.5, full));
    }

    [Fact]
    public void WorksOnAVerticalTaskbar()
    {
        var bar = new Rectangle(0, 0, 62, 1080);
        var tray = new Rectangle(0, 900, 62, 180);
        var apps = new List<Rectangle> { new(8, 10, 46, 46), new(8, 60, 46, 46) };
        var r = WidgetPlacement.OnTaskbar(TaskbarEdge.Left, bar, tray, apps, new Size(62, 40), WidgetPosition.NextToApps, Rectangle.Empty, 4, 0);
        Assert.Equal(new Rectangle(0, 110, 62, 40), r);
    }

    [Theory]
    [InlineData(WidgetPosition.TopLeft, 12, 12)]
    [InlineData(WidgetPosition.TopCenter, 920, 12)]
    [InlineData(WidgetPosition.TopRight, 1828, 12)]
    [InlineData(WidgetPosition.BottomLeft, 12, 972)]
    [InlineData(WidgetPosition.BottomCenter, 920, 972)]
    [InlineData(WidgetPosition.BottomRight, 1828, 972)]
    public void FloatingCorners(WidgetPosition position, int x, int y) =>
        Assert.Equal(new Rectangle(x, y, 80, 48), WidgetPlacement.Floating(Area, Widget, position, 12, 0, 0));

    [Fact]
    public void DroppedFloatingWidgetStaysWhereItWasDropped()
    {
        var second = new Rectangle(1920, 0, 2560, 1392);
        var dropped = new Rectangle(2500, 333, 80, 48);
        var (x, y) = WidgetPlacement.Fractions(second, dropped);
        Assert.Equal(dropped, WidgetPlacement.Floating(second, Widget, WidgetPosition.FreeOnScreen, 12, x, y));
    }

    [Theory]
    [InlineData(-5, 7)]
    [InlineData(0.2, double.MaxValue)]
    public void DamagedFractionsStayOnTheScreen(double x, double y) =>
        Assert.True(Area.Contains(WidgetPlacement.Floating(Area, Widget, WidgetPosition.FreeOnScreen, 12, x, y)));

    [Theory]
    [InlineData(0, WidgetPosition.NextToTray)]
    [InlineData(14, WidgetPosition.BottomCenter)]
    [InlineData(7, WidgetPosition.NextToTray)]
    [InlineData(-1, WidgetPosition.NextToTray)]
    public void UnknownStoredPositionFallsBackToTheTray(int stored, WidgetPosition expected) => Assert.Equal(expected, WidgetPlacement.Parse(stored));
}
