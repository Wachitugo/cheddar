using System.Runtime.InteropServices;
using Cheddar.Core.Display;

namespace Cheddar.Windows.Taskbar;

/// <summary>
/// Battery on Cheddar's taskbar button: a progress bar (green / yellow / red) and an overlay badge with the
/// percentage, through <c>ITaskbarList3</c>. Works while the main window has a taskbar button.
/// The COM object is created with <c>CoCreateInstance</c> and called through its vtable directly, so it does
/// not depend on the runtime's COM interop (the managed cast failed on some systems).
/// </summary>
internal static unsafe class TaskbarButton
{
    /// <summary>Sent by Explorer when a window's taskbar button exists (only then ITaskbarList3 calls work).</summary>
    public static readonly int ButtonCreatedMessage = RegisterWindowMessage("TaskbarButtonCreated");

    private static readonly Guid ClsidTaskbarList = new("56FDF344-FD6D-11d0-958A-006097C9A090");
    // ITaskbarList4 extends ITaskbarList3 (same vtable for the slots used here). Asking for ITaskbarList4
    // works where the ITaskbarList3 query returned E_NOINTERFACE (seen on Windows Server 2025 in CI).
    private static readonly Guid IidTaskbarList4 = new("c43dc798-95d1-4bea-9030-bb99e2983a1a");

    // vtable slots: IUnknown 0–2, ITaskbarList.HrInit 3, ITaskbarList3.SetProgressValue 9,
    // SetProgressState 10, SetOverlayIcon 18.
    private const int SlotHrInit = 3;
    private const int SlotSetProgressValue = 9;
    private const int SlotSetProgressState = 10;
    private const int SlotSetOverlayIcon = 18;

    private static IntPtr _list;
    private static bool _failed;

    private static IntPtr List
    {
        get
        {
            if (_list != IntPtr.Zero || _failed) return _list;
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            {
                Shell.Debug("ITaskbarList3 failed: called outside the UI thread");
                return IntPtr.Zero;
            }
            var clsid = ClsidTaskbarList;
            var iid = IidTaskbarList4;
            var hr = CoCreateInstance(ref clsid, IntPtr.Zero, CLSCTX_INPROC_SERVER, ref iid, out var list);
            if (hr < 0 || list == IntPtr.Zero)
            {
                _failed = true;
                Shell.Debug($"ITaskbarList3 unavailable: 0x{hr:X8}");
                return IntPtr.Zero;
            }
            hr = ((delegate* unmanaged[Stdcall]<IntPtr, int>)Slot(list, SlotHrInit))(list);
            if (hr < 0)
            {
                Marshal.Release(list);
                _failed = true;
                Shell.Debug($"ITaskbarList3.HrInit failed: 0x{hr:X8}");
                return IntPtr.Zero;
            }
            _list = list;
            return _list;
        }
    }

    private static IntPtr Slot(IntPtr obj, int index) => (*(IntPtr**)obj)[index];

    /// <param name="percent"><c>null</c> clears the progress and the badge.</param>
    public static void Apply(IntPtr hwnd, int? percent, int threshold, Icon? overlay, string description)
    {
        if (hwnd == IntPtr.Zero) return;
        var list = List;
        if (list == IntPtr.Zero) return;
        var (state, value) = TaskbarLogic.Progress(percent, threshold);
        var hrState = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int, int>)Slot(list, SlotSetProgressState))(list, hwnd, (int)state);
        var hrValue = state == TaskbarProgressState.None ? 0
            : ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, ulong, ulong, int>)Slot(list, SlotSetProgressValue))(list, hwnd, (ulong)value, 100);
        int hrOverlay;
        fixed (char* text = overlay is null ? null : description)
        {
            hrOverlay = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, char*, int>)Slot(list, SlotSetOverlayIcon))(
                list, hwnd, overlay?.Handle ?? IntPtr.Zero, text);
        }
        Shell.Debug($"taskbar button {hwnd}: {state} {value} badge={overlay is not null} hr=0x{hrState:X8}/0x{hrValue:X8}/0x{hrOverlay:X8}");
    }

    public static void Clear(IntPtr hwnd) => Apply(hwnd, null, 0, null, "");

    private const uint CLSCTX_INPROC_SERVER = 1;

    [DllImport("ole32.dll")]
    private static extern int CoCreateInstance(ref Guid clsid, IntPtr outer, uint context, ref Guid iid, out IntPtr obj);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegisterWindowMessage(string name);
}
