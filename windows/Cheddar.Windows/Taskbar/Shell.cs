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

    /// <summary>A full-screen app, game or presentation is in front (<c>SHQueryUserNotificationState</c>).</summary>
    public static bool IsFullscreenAppRunning()
    {
        try { return SHQueryUserNotificationState(out var state) == 0 && TaskbarLogic.IsFullscreenState(state); }
        catch { return false; }
    }

    /// <summary><c>true</c> if the taskbar uses the dark theme (default on Windows 10/11).</summary>
    public static bool IsTaskbarDark()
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
        var identifier = new NOTIFYICONIDENTIFIER { cbSize = Marshal.SizeOf<NOTIFYICONIDENTIFIER>(), hWnd = hwnd, uID = (uint)id };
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

    private static bool TryIdentity(NotifyIcon icon, out IntPtr hwnd, out int id)
    {
        hwnd = IntPtr.Zero;
        id = 0;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var fields = typeof(NotifyIcon).GetFields(flags);
        var idField = fields.FirstOrDefault(f => f.FieldType == typeof(int) && f.Name.TrimStart('_').Equals("id", StringComparison.OrdinalIgnoreCase));
        var windowField = fields.FirstOrDefault(f => typeof(NativeWindow).IsAssignableFrom(f.FieldType));
        if (idField?.GetValue(icon) is not int value || windowField?.GetValue(icon) is not NativeWindow window) return false;
        hwnd = window.Handle;
        id = value;
        return hwnd != IntPtr.Zero;
    }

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
}
