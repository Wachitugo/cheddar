using System.Reflection;
using System.Runtime.InteropServices;
using Cheddar.Core.Display;

namespace Cheddar.Windows.Taskbar;

/// <summary>Taskbar geometry and state from the shell (<c>Shell_TrayWnd</c>, <c>SHAppBarMessage</c>, <c>Shell_NotifyIconGetRect</c>).</summary>
internal static class Shell
{
    public sealed record TaskbarInfo(IntPtr Handle, Rectangle Bounds, TaskbarEdge Edge, Rectangle Tray, Rectangle Monitor, bool AutoHide, int Dpi);

    /// <summary>Primary taskbar, or <c>null</c> when Explorer is not running.</summary>
    public static TaskbarInfo? PrimaryTaskbar()
    {
        var handle = FindWindow("Shell_TrayWnd", null);
        if (handle == IntPtr.Zero || !GetWindowRect(handle, out var r)) return null;
        var bounds = r.ToRectangle();

        var data = new APPBARDATA { cbSize = Marshal.SizeOf<APPBARDATA>(), hWnd = handle };
        var monitor = Screen.FromHandle(handle).Bounds;
        var edge = SHAppBarMessage(ABM_GETTASKBARPOS, ref data) != IntPtr.Zero && data.uEdge is >= 0 and <= 3
            ? (TaskbarEdge)data.uEdge
            : TaskbarLogic.InferEdge(bounds, monitor);
        var state = new APPBARDATA { cbSize = Marshal.SizeOf<APPBARDATA>(), hWnd = handle };
        var autoHide = ((long)SHAppBarMessage(ABM_GETSTATE, ref state) & ABS_AUTOHIDE) != 0;

        var tray = Rectangle.Empty;
        var notify = FindWindowEx(handle, IntPtr.Zero, "TrayNotifyWnd", null);
        if (notify != IntPtr.Zero && GetWindowRect(notify, out var t))
        {
            var rect = t.ToRectangle();
            // On Windows 11 the legacy TrayNotifyWnd can be an empty placeholder: ignore it then.
            if (rect.Width > 0 && rect.Height > 0 && bounds.IntersectsWith(rect)) tray = rect;
        }
        var dpi = 96;
        try { dpi = (int)GetDpiForWindow(handle); } catch (EntryPointNotFoundException) { }
        return new TaskbarInfo(handle, bounds, edge, tray, monitor, autoHide, dpi == 0 ? 96 : dpi);
    }

    /// <summary>A full-screen app, game, video or presentation is in front.</summary>
    public static bool IsFullscreenAppRunning()
    {
        try
        {
            if (SHQueryUserNotificationState(out var state) == 0 && TaskbarLogic.IsFullscreenState(state)) return true;
            var foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero || !GetWindowRect(foreground, out var r)) return false;
            var name = new System.Text.StringBuilder(64);
            GetClassName(foreground, name, name.Capacity);
            return TaskbarLogic.IsFullscreenWindow(name.ToString(), r.ToRectangle(), Screen.FromHandle(foreground).Bounds);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Whether the taskbar looks dark: a few pixels along its inner edge are sampled (the theme setting can
    /// differ from what is drawn, e.g. with accent colors), falling back to <c>SystemUsesLightTheme</c>.
    /// </summary>
    public static bool IsTaskbarDark()
    {
        var fallback = IsTaskbarDarkSetting();
        if (PrimaryTaskbar() is not { } bar) return fallback;
        var samples = new List<Color>();
        var dc = GetDC(IntPtr.Zero);
        try
        {
            var b = bar.Bounds;
            foreach (var f in new[] { 0.1, 0.35, 0.65, 0.9 })
            {
                var point = TaskbarLogic.IsHorizontal(bar.Edge)
                    ? new Point(b.Left + (int)(b.Width * f), bar.Edge == TaskbarEdge.Bottom ? b.Top + 3 : b.Bottom - 4)
                    : new Point(bar.Edge == TaskbarEdge.Right ? b.Left + 3 : b.Right - 4, b.Top + (int)(b.Height * f));
                var color = GetPixel(dc, point.X, point.Y);
                if (color != CLR_INVALID) samples.Add(Color.FromArgb((int)(color & 0xFF), (int)((color >> 8) & 0xFF), (int)((color >> 16) & 0xFF)));
            }
        }
        catch
        {
            return fallback;
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, dc);
        }
        return TaskbarLogic.IsDarkBackground(samples, fallback);
    }

    private static bool IsTaskbarDarkSetting()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("SystemUsesLightTheme") is not int light || light == 0;
        }
        catch
        {
            return true;
        }
    }

    /// <summary>
    /// Screen rectangle of a <see cref="NotifyIcon"/>. WinForms does not expose the icon's window and id, so
    /// they are read by reflection; <c>null</c> when that fails (the pin guide is then only offered in Preferences).
    /// </summary>
    public static (bool Known, bool Found, Rectangle Bounds) NotifyIconRect(NotifyIcon icon)
    {
        if (!TryIdentity(icon, out var hwnd, out var id)) return (false, false, Rectangle.Empty);
        var identifier = new NOTIFYICONIDENTIFIER { cbSize = Marshal.SizeOf<NOTIFYICONIDENTIFIER>(), hWnd = hwnd, uID = id };
        try
        {
            var hr = Shell_NotifyIconGetRect(ref identifier, out var rect);
            return hr == 0 ? (true, true, rect.ToRectangle()) : (true, false, Rectangle.Empty);
        }
        catch
        {
            return (false, false, Rectangle.Empty);
        }
    }

    private static bool TryIdentity(NotifyIcon icon, out IntPtr hwnd, out uint id)
    {
        hwnd = IntPtr.Zero;
        id = 0;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var fields = typeof(NotifyIcon).GetFields(flags);
        // .NET 8: "uint _id" and "NotifyIconNativeWindow _window".
        var idField = fields.FirstOrDefault(f => f.Name.TrimStart('_').Equals("id", StringComparison.OrdinalIgnoreCase)
            && (f.FieldType == typeof(int) || f.FieldType == typeof(uint)));
        var windowField = fields.FirstOrDefault(f => typeof(NativeWindow).IsAssignableFrom(f.FieldType));
        var value = idField?.GetValue(icon);
        if (value is null || windowField?.GetValue(icon) is not NativeWindow window)
        {
            Debug($"NotifyIcon fields not found: {string.Join(", ", fields.Select(f => $"{f.FieldType.Name} {f.Name}"))}");
            return false;
        }
        hwnd = window.Handle;
        id = Convert.ToUInt32(value, System.Globalization.CultureInfo.InvariantCulture);
        return hwnd != IntPtr.Zero;
    }

    /// <summary>Windows 11 (build 22000+): the taskbar icons can be centered.</summary>
    public static bool IsWindows11 => Environment.OSVersion.Version.Build >= 22000;

    /// <summary><c>TaskbarAl</c>: 0 = left-aligned icons, 1 = centered (the Windows 11 default when missing).</summary>
    public static int? TaskbarAlignment()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced");
            return key?.GetValue("TaskbarAl") is int value ? value : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Whether the widget can sit at the start of the taskbar (free space only with centered icons).</summary>
    public static bool StartPositionAvailable() => TaskbarLogic.StartPositionAvailable(IsWindows11, TaskbarAlignment());

    public static void OpenTaskbarSettings() => TrayApp.Open("ms-settings:taskbar");

    // ---- Win32 ----

    private const int ABM_GETSTATE = 0x4;
    private const int ABM_GETTASKBARPOS = 0x5;
    private const int ABS_AUTOHIDE = 0x1;

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left, Top, Right, Bottom;
        public readonly Rectangle ToRectangle() => Rectangle.FromLTRB(Left, Top, Right, Bottom);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct APPBARDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uCallbackMessage;
        public int uEdge;
        public RECT rc;
        public IntPtr lParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NOTIFYICONIDENTIFIER
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uID;
        public Guid guidItem;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string className, string? windowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr childAfter, string className, string? windowName);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("shell32.dll")]
    private static extern IntPtr SHAppBarMessage(int message, ref APPBARDATA data);

    [DllImport("shell32.dll")]
    private static extern int Shell_NotifyIconGetRect(ref NOTIFYICONIDENTIFIER identifier, out RECT rect);

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int state);

    private const uint CLR_INVALID = 0xFFFFFFFF;

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder name, int max);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern uint GetPixel(IntPtr dc, int x, int y);

    private const uint MSGFLT_ALLOW = 1;

    [DllImport("user32.dll")]
    private static extern bool ChangeWindowMessageFilterEx(IntPtr hwnd, int message, uint action, IntPtr info);

    /// <summary>
    /// Lets Explorer's broadcast messages (TaskbarCreated, TaskbarButtonCreated) reach a window even when
    /// Cheddar runs elevated (UIPI blocks them otherwise).
    /// </summary>
    public static void AllowShellMessage(IntPtr hwnd, int message)
    {
        if (hwnd == IntPtr.Zero || message == 0) return;
        try { ChangeWindowMessageFilterEx(hwnd, message, MSGFLT_ALLOW, IntPtr.Zero); }
        catch { /* best effort */ }
    }

    /// <summary>CHEDDAR_DEBUG_TASKBAR=1 writes taskbar diagnostics to %TEMP%\cheddar-taskbar.txt.</summary>
    public static void Debug(string message)
    {
        if (Environment.GetEnvironmentVariable("CHEDDAR_DEBUG_TASKBAR") != "1") return;
        try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "cheddar-taskbar.txt"), $"{DateTime.Now:O} {message}{Environment.NewLine}"); }
        catch (IOException) { }
    }
}
