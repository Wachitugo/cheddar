using System.Drawing;

namespace Cheddar.Core.Display;

/// <summary>Where the widget goes for every <see cref="WidgetPosition"/> (no Win32 calls, so it is unit-tested).</summary>
public static class WidgetPlacement
{
    public static bool IsFloating(WidgetPosition position) => (int)position >= 10;

    /// <summary>The position stored in settings.json, or next to the tray when the number is unknown.</summary>
    public static WidgetPosition Parse(int value) =>
        Enum.IsDefined(typeof(WidgetPosition), value) ? (WidgetPosition)value : WidgetPosition.NextToTray;

    /// <summary>
    /// Rectangle on the taskbar, or <c>null</c> when there is no free space: it never covers a button. The fixed
    /// ends hide when their spot is taken; next to the apps and dragged positions move to the closest free gap.
    /// </summary>
    /// <param name="fraction">Dragged position along the taskbar, 0…1.</param>
    public static Rectangle? OnTaskbar(TaskbarEdge edge, Rectangle taskbar, Rectangle tray, IReadOnlyList<Rectangle> obstacles,
        Size widget, WidgetPosition position, Rectangle leadingButton, int margin, double fraction)
    {
        if (position is not (WidgetPosition.NextToApps or WidgetPosition.FreeOnTaskbar))
            return TaskbarLogic.PlaceWidget(edge, taskbar, tray, obstacles, widget, position, leadingButton, margin);
        if (widget.Width <= 0 || widget.Height <= 0 || taskbar.IsEmpty) return null;

        var horizontal = TaskbarLogic.IsHorizontal(edge);
        (int Start, int End) Span(Rectangle r) => horizontal ? (r.Left, r.Right) : (r.Top, r.Bottom);
        var bar = Span(taskbar);
        var length = horizontal ? widget.Width : widget.Height;
        var trayStart = tray.IsEmpty ? bar.End : Math.Clamp(Span(tray).Start, bar.Start, bar.End);
        var taken = obstacles.Where(o => !o.IsEmpty && o.IntersectsWith(taskbar)).Select(Span)
            .Where(o => o.Start < trayStart).OrderBy(o => o.Start).ToList();

        var desired = position == WidgetPosition.NextToApps
            ? (taken.Count == 0 ? trayStart - margin - length : taken.Max(o => o.End) + margin)
            : bar.Start + (int)Math.Round(Math.Clamp(fraction, 0, 1) * Math.Max(0, bar.End - bar.Start - length));

        // Free gaps between buttons, up to the tray.
        int? best = null;
        var from = bar.Start;
        foreach (var (start, end) in taken.Append((trayStart, trayStart)))
        {
            var first = from + margin;
            var last = start - margin - length;
            if (last >= first)
            {
                var candidate = Math.Clamp(desired, first, last);
                if (best is null || Math.Abs(candidate - desired) < Math.Abs(best.Value - desired)) best = candidate;
            }
            from = Math.Max(from, end);
        }
        if (best is not { } at) return null;
        return horizontal
            ? new Rectangle(at, taskbar.Top + (taskbar.Height - widget.Height) / 2, widget.Width, widget.Height)
            : new Rectangle(taskbar.Left + (taskbar.Width - widget.Width) / 2, at, widget.Width, widget.Height);
    }

    /// <summary>Rectangle of the floating widget inside the screen's working area (without the taskbar).</summary>
    /// <param name="x">Dragged position, 0…1 of the free width.</param>
    /// <param name="y">Dragged position, 0…1 of the free height.</param>
    public static Rectangle Floating(Rectangle area, Size widget, WidgetPosition position, int margin, double x, double y)
    {
        var freeX = Math.Max(0, area.Width - widget.Width);
        var freeY = Math.Max(0, area.Height - widget.Height);
        var left = Math.Min(margin, freeX);
        var top = Math.Min(margin, freeY);
        var (dx, dy) = position switch
        {
            WidgetPosition.TopLeft => (left, top),
            WidgetPosition.TopCenter => (freeX / 2, top),
            WidgetPosition.TopRight => (freeX - left, top),
            WidgetPosition.BottomLeft => (left, freeY - top),
            WidgetPosition.BottomCenter => (freeX / 2, freeY - top),
            WidgetPosition.BottomRight => (freeX - left, freeY - top),
            _ => ((int)Math.Round(Math.Clamp(x, 0, 1) * freeX), (int)Math.Round(Math.Clamp(y, 0, 1) * freeY)),
        };
        return new Rectangle(area.Left + dx, area.Top + dy, widget.Width, widget.Height);
    }

    /// <summary>Where a dragged widget was dropped, as the 0…1 fractions that <see cref="OnTaskbar"/> and <see cref="Floating"/> take.</summary>
    public static (double X, double Y) Fractions(Rectangle area, Rectangle widget)
    {
        static double Part(int offset, int free) => free <= 0 ? 0 : Math.Clamp(offset / (double)free, 0, 1);
        return (Part(widget.Left - area.Left, area.Width - widget.Width), Part(widget.Top - area.Top, area.Height - widget.Height));
    }
}
