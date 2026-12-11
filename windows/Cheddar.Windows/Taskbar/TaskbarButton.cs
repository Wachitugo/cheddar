using System.Runtime.InteropServices;
using Cheddar.Core.Display;

namespace Cheddar.Windows.Taskbar;

/// <summary>
/// Battery on Cheddar's taskbar button: a progress bar (green / yellow / red) and an overlay badge with the
/// percentage, through <c>ITaskbarList3</c>. Works while the main window has a taskbar button.
/// </summary>
internal static class TaskbarButton
{
    /// <summary>Sent by Explorer when a window's taskbar button exists (only then ITaskbarList3 calls work).</summary>
    public static readonly int ButtonCreatedMessage = RegisterWindowMessage("TaskbarButtonCreated");

    private static ITaskbarList3? _list;
    private static bool _failed;

    private static ITaskbarList3? List
    {
        get
        {
            if (_list is not null || _failed) return _list;
            try
            {
                var list = (ITaskbarList3)new CTaskbarList();
                list.HrInit();
                _list = list;
            }
            catch (Exception e)
            {
                _failed = true; // Explorer not running or the interface is unavailable.
                Shell.Debug($"ITaskbarList3 unavailable: {e.Message}");
            }
            return _list;
        }
    }

    /// <param name="percent"><c>null</c> clears the progress and the badge.</param>
    public static void Apply(IntPtr hwnd, int? percent, int threshold, Icon? overlay, string description)
    {
        if (hwnd == IntPtr.Zero || List is not { } list) return;
        try
        {
            var (state, value) = TaskbarLogic.Progress(percent, threshold);
            list.SetProgressState(hwnd, state);
            if (state != TaskbarProgressState.None) list.SetProgressValue(hwnd, (ulong)value, 100);
            list.SetOverlayIcon(hwnd, overlay?.Handle ?? IntPtr.Zero, overlay is null ? null : description);
            Shell.Debug($"taskbar button {hwnd}: {state} {value} badge={overlay is not null}");
        }
        catch (Exception e)
        {
            Shell.Debug($"taskbar button {hwnd} failed: {e.Message}");
            // The taskbar restarted between calls: the next refresh tries again.
        }
    }

    public static void Clear(IntPtr hwnd) => Apply(hwnd, null, 0, null, "");

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegisterWindowMessage(string name);

    [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090"), ClassInterface(ClassInterfaceType.None)]
    private class CTaskbarList { }

    /// <summary>ITaskbarList, ITaskbarList2 and ITaskbarList3 methods, in vtable order.</summary>
    [ComImport, Guid("ea1afb91-9e28-4b86-90e9-9e9f8a5eee6f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ITaskbarList3
    {
        void HrInit();
        void AddTab(IntPtr hwnd);
        void DeleteTab(IntPtr hwnd);
        void ActivateTab(IntPtr hwnd);
        void SetActiveAlt(IntPtr hwnd);
        void MarkFullscreenWindow(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool fullscreen);
        void SetProgressValue(IntPtr hwnd, ulong completed, ulong total);
        void SetProgressState(IntPtr hwnd, TaskbarProgressState state);
        void RegisterTab(IntPtr tab, IntPtr mdi);
        void UnregisterTab(IntPtr tab);
        void SetTabOrder(IntPtr tab, IntPtr insertBefore);
        void SetTabActive(IntPtr tab, IntPtr mdi, uint reserved);
        void ThumbBarAddButtons(IntPtr hwnd, uint count, IntPtr buttons);
        void ThumbBarUpdateButtons(IntPtr hwnd, uint count, IntPtr buttons);
        void ThumbBarSetImageList(IntPtr hwnd, IntPtr imageList);
        void SetOverlayIcon(IntPtr hwnd, IntPtr icon, [MarshalAs(UnmanagedType.LPWStr)] string? description);
        void SetThumbnailTooltip(IntPtr hwnd, [MarshalAs(UnmanagedType.LPWStr)] string? tip);
        void SetThumbnailClip(IntPtr hwnd, IntPtr clip);
    }
}
