using System.Drawing;

namespace Cheddar.Core.Display;

/// <summary>Battery level bands shared by the tray icon, the taskbar button and the taskbar widget.</summary>
public enum BatteryBand { Unknown, Low, Medium, High }

/// <summary>Taskbar edge of the screen (values match <c>ABE_*</c> from <c>SHAppBarMessage</c>).</summary>
public enum TaskbarEdge { Left = 0, Top = 1, Right = 2, Bottom = 3 }

/// <summary>Taskbar button progress state (values match <c>TBPFLAG</c> of <c>ITaskbarList3</c>).</summary>
public enum TaskbarProgressState { None = 0, Indeterminate = 1, Normal = 2, Error = 4, Paused = 8 }

/// <summary>Where the widget goes: on the taskbar (below 10) or floating over the screen. Stored in settings.json as a number.</summary>
public enum WidgetPosition
{
    NextToTray = 0, StartOfTaskbar = 1, NextToApps = 2,
    /// <summary>Wherever the user dragged it along the taskbar.</summary>
    FreeOnTaskbar = 3,
    TopLeft = 10, TopCenter = 11, TopRight = 12, BottomLeft = 13, BottomCenter = 14, BottomRight = 15,
    /// <summary>Wherever the user dragged it on the screen.</summary>
    FreeOnScreen = 16,
}

/// <summary>Pure decisions behind the taskbar features (no Win32 calls, so they are unit-tested).</summary>
public static class TaskbarLogic
{
    /// <summary>Low at or below the threshold, medium up to twice the threshold, high above.</summary>
    public static BatteryBand Band(int? percent, int threshold)
    {
        if (percent is not { } p) return BatteryBand.Unknown;
        if (p <= threshold) return BatteryBand.Low;
        if (p <= threshold * 2) return BatteryBand.Medium;
        return BatteryBand.High;
    }

    /// <summary>Taskbar button progress: green (normal), yellow (paused) or red (error), filled to the percentage.</summary>
    public static (TaskbarProgressState State, int Value) Progress(int? percent, int threshold)
    {
        if (percent is not { } p) return (TaskbarProgressState.None, 0);
        var value = Math.Clamp(p, 0, 100);
        // A 0 % bar is invisible: keep a sliver so the red state can be seen.
        var shown = Math.Max(value, 3);
        return Band(p, threshold) switch
        {
            BatteryBand.Low => (TaskbarProgressState.Error, shown),
            BatteryBand.Medium => (TaskbarProgressState.Paused, shown),
            _ => (TaskbarProgressState.Normal, shown),
        };
    }

    /// <summary>Digits drawn in the tray icon (0…100, never "99+").</summary>
    public static string IconText(int percent) => Math.Clamp(percent, 0, 100).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Small icon size for a DPI (<c>SM_CXSMICON</c> is 16 px at 96 DPI).</summary>
    public static int IconSizeForDpi(int dpi) => Math.Max(16, (int)Math.Round(16 * Math.Max(96, dpi) / 96.0));

    /// <summary>Taskbar edge inferred from its rectangle when <c>ABM_GETTASKBARPOS</c> is not available.</summary>
    public static TaskbarEdge InferEdge(Rectangle taskbar, Rectangle screen)
    {
        if (taskbar.Width >= taskbar.Height)
            return taskbar.Top - screen.Top < screen.Bottom - taskbar.Bottom ? TaskbarEdge.Top : TaskbarEdge.Bottom;
        return taskbar.Left - screen.Left < screen.Right - taskbar.Right ? TaskbarEdge.Left : TaskbarEdge.Right;
    }

    public static bool IsHorizontal(TaskbarEdge edge) => edge is TaskbarEdge.Top or TaskbarEdge.Bottom;

    /// <summary>Logical pixels → physical pixels for a DPI (96 = 100 %).</summary>
    public static int Scale(int logical, int dpi) => (int)Math.Round(logical * Math.Max(96, dpi) / 96.0);

    /// <summary>Font size of the widget text in pixels: 9 pt, like the taskbar clock (12 px at 100 %).</summary>
    public static float WidgetFontPixels(int dpi) => 12f * Math.Max(96, dpi) / 96f;

    /// <summary>Mouse glyph of the widget: 16 logical pixels.</summary>
    public static int WidgetIconPixels(int dpi) => Scale(16, dpi);

    /// <summary>
    /// Widget size from its measured text (physical pixels): padding 6, a 16 px mouse, a 4 px gap and the text
    /// on a horizontal taskbar; the mouse above the text on a vertical one. Never thicker than the bar.
    /// </summary>
    public static Size WidgetSize(TaskbarEdge edge, Rectangle taskbar, int dpi, Size text)
    {
        var pad = Scale(6, dpi);
        var icon = WidgetIconPixels(dpi);
        var gap = Scale(4, dpi);
        if (IsHorizontal(edge))
        {
            var height = Math.Min(taskbar.Height, Math.Max(icon, text.Height) + 2 * Scale(4, dpi));
            return new Size(pad + icon + gap + text.Width + pad, Math.Max(1, height));
        }
        var width = Math.Min(taskbar.Width, Math.Max(icon, text.Width) + 2 * pad);
        return new Size(Math.Max(1, width), pad + icon + gap + text.Height + pad);
    }

    /// <summary>
    /// "Start of the taskbar" needs free space there: only Windows 11 with centered icons has it
    /// (<c>TaskbarAl</c> = 1 or missing). Left-aligned icons (<c>TaskbarAl</c> = 0) and Windows 10 start at the edge.
    /// </summary>
    public static bool StartPositionAvailable(bool isWindows11, int? taskbarAlignment) => isWindows11 && taskbarAlignment != 0;

    public static WidgetPosition EffectivePosition(WidgetPosition requested, bool startAvailable) =>
        requested == WidgetPosition.StartOfTaskbar && !startAvailable ? WidgetPosition.NextToTray : requested;

    /// <summary>
    /// Widget rectangle on the taskbar, or <c>null</c> when it would cover something: it never overlaps a
    /// taskbar button (Start, search, apps, tray) — Cheddar hides the widget instead and the tray icon and
    /// taskbar button keep showing the battery.
    /// </summary>
    /// <param name="tray">Notification area; empty when unknown (the end of the bar is used).</param>
    /// <param name="obstacles">Taskbar buttons and boxes (from UI Automation); empty when unknown.</param>
    /// <param name="leadingButton">Last button before the free space at the start (the Widgets/weather button on
    /// Windows 11); empty to use the start of the bar.</param>
    public static Rectangle? PlaceWidget(TaskbarEdge edge, Rectangle taskbar, Rectangle tray, IReadOnlyList<Rectangle> obstacles,
        Size widget, WidgetPosition position, Rectangle leadingButton, int margin)
    {
        if (widget.Width <= 0 || widget.Height <= 0 || taskbar.IsEmpty) return null;
        Rectangle r;
        if (IsHorizontal(edge))
        {
            var y = taskbar.Top + (taskbar.Height - widget.Height) / 2;
            int x;
            if (position == WidgetPosition.StartOfTaskbar)
                x = leadingButton.IsEmpty ? taskbar.Left + margin : leadingButton.Right + margin;
            else
                x = (tray.IsEmpty ? taskbar.Right : Math.Clamp(tray.Left, taskbar.Left, taskbar.Right)) - margin - widget.Width;
            r = new Rectangle(x, y, widget.Width, widget.Height);
        }
        else
        {
            var x = taskbar.Left + (taskbar.Width - widget.Width) / 2;
            int y;
            if (position == WidgetPosition.StartOfTaskbar)
                y = leadingButton.IsEmpty ? taskbar.Top + margin : leadingButton.Bottom + margin;
            else
                y = (tray.IsEmpty ? taskbar.Bottom : Math.Clamp(tray.Top, taskbar.Top, taskbar.Bottom)) - margin - widget.Height;
            r = new Rectangle(x, y, widget.Width, widget.Height);
        }
        if (!taskbar.Contains(r)) return null;
        // Keep a small gap around the buttons too.
        var gap = Math.Max(0, margin / 2);
        var area = IsHorizontal(edge) ? Rectangle.Inflate(r, gap, 0) : Rectangle.Inflate(r, 0, gap);
        foreach (var o in obstacles)
        {
            if (o.IsEmpty || !o.IntersectsWith(taskbar)) continue;
            if (o.IntersectsWith(area)) return null;
        }
        return r;
    }

    /// <summary>An auto-hidden taskbar slid off screen: less than half of it is on the monitor.</summary>
    public static bool IsTaskbarHidden(Rectangle taskbar, Rectangle monitor)
    {
        if (taskbar.Width <= 0 || taskbar.Height <= 0) return true;
        var visible = Rectangle.Intersect(taskbar, monitor);
        long area = (long)taskbar.Width * taskbar.Height;
        long shown = (long)Math.Max(0, visible.Width) * Math.Max(0, visible.Height);
        return shown * 2 < area;
    }

    /// <summary>
    /// <c>SHQueryUserNotificationState</c>: Direct3D full screen (3) and presentation mode (4) hide the widget.
    /// "Busy" (2) is not used: it is also reported when the desktop itself has the focus.
    /// </summary>
    public static bool IsFullscreenState(int quns) => quns is 3 or 4;

    /// <summary>Desktop and taskbar windows cover the monitor but are not full-screen apps.</summary>
    public static bool IsShellWindowClass(string className) => className is
        "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "CheddarTaskbarWidget" or "";

    /// <summary>A foreground window that covers the whole monitor and is not the desktop or the taskbar.</summary>
    public static bool IsFullscreenWindow(string className, Rectangle window, Rectangle monitor) =>
        !IsShellWindowClass(className) && window.Contains(monitor);

    /// <summary>Taskbar background is dark when the median luminance of a few sampled pixels is below the middle.</summary>
    public static bool IsDarkBackground(IReadOnlyList<Color> samples, bool fallback)
    {
        if (samples.Count == 0) return fallback;
        var luminances = samples.Select(c => 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B).OrderBy(l => l).ToList();
        return luminances[luminances.Count / 2] < 128;
    }

    public static bool ShouldShowWidget(bool enabled, bool taskbarFound, bool taskbarHidden, bool fullscreen) =>
        enabled && taskbarFound && !taskbarHidden && !fullscreen;

    /// <summary>
    /// The tray icon is in the overflow (behind "^") when <c>Shell_NotifyIconGetRect</c> fails or returns a
    /// rectangle that is not on the taskbar.
    /// </summary>
    /// <param name="tray">Notification area; on Windows 11 a hidden icon reports the rectangle of the ^ button,
    /// which is the first element of the notification area.</param>
    public static bool IsIconHidden(bool rectFound, Rectangle icon, Rectangle taskbar, Rectangle tray = default)
    {
        if (!rectFound || icon.Width <= 0 || icon.Height <= 0 || taskbar.IsEmpty) return true;
        if (!tray.IsEmpty && Math.Abs(icon.Left - tray.Left) <= 2 && Math.Abs(icon.Top - tray.Top) <= 2) return true;
        var overlap = Rectangle.Intersect(icon, taskbar);
        return overlap.Width * 2 < icon.Width || overlap.Height * 2 < icon.Height;
    }

    /// <summary>Show the "pin the icon" guide only when the icon is enabled, hidden in the overflow and not dismissed.</summary>
    public static bool ShouldShowPinGuide(bool trayIconEnabled, bool iconHidden, bool dismissed) =>
        trayIconEnabled && iconHidden && !dismissed;
}
