using System.Runtime.InteropServices;

namespace Cheddar.Windows.Taskbar;

/// <summary>
/// What is drawn on the taskbar, read with UI Automation (no WPF dependency: a minimal COM interop).
/// The widget uses it to find free space and never cover Start, search, app or tray buttons.
/// </summary>
internal sealed record TaskbarLayout(IReadOnlyList<Rectangle> Obstacles, Rectangle Tray, Rectangle LeadingButton)
{
    public static readonly TaskbarLayout Unknown = new([], Rectangle.Empty, Rectangle.Empty);

    public bool IsUnknown => Obstacles.Count == 0;

    private const int UIA_BoundingRectanglePropertyId = 30001;
    private const int UIA_ControlTypePropertyId = 30003;
    private const int UIA_AutomationIdPropertyId = 30011;
    private const int UIA_ClassNamePropertyId = 30012;
    private const int UIA_ButtonControlTypeId = 50000;
    private const int UIA_EditControlTypeId = 50004;
    private const int UIA_ListItemControlTypeId = 50007;
    private const int UIA_MenuItemControlTypeId = 50011;
    private const int UIA_SplitButtonControlTypeId = 50031;
    private const int TreeScope_Descendants = 4;

    /// <summary>Reads the layout of the taskbar window (physical pixels). Call it off the UI thread: it is cross-process.</summary>
    public static TaskbarLayout Read(IntPtr taskbar, Rectangle bounds)
    {
        try
        {
            var automation = (IUIAutomation)new CUIAutomation();
            var root = automation.ElementFromHandle(taskbar);
            var all = root.FindAll(TreeScope_Descendants, automation.CreateTrueCondition());
            var obstacles = new List<Rectangle>();
            var tray = Rectangle.Empty;
            var leading = Rectangle.Empty;
            var count = all.get_Length();
            for (var i = 0; i < count; i++)
            {
                var e = all.GetElement(i);
                if (Bounds(e) is not { } r || r.Width <= 0 || r.Height <= 0 || !r.IntersectsWith(bounds)) continue;
                var className = e.GetCurrentPropertyValue(UIA_ClassNamePropertyId) as string ?? "";
                var id = e.GetCurrentPropertyValue(UIA_AutomationIdPropertyId) as string ?? "";
                var type = e.GetCurrentPropertyValue(UIA_ControlTypePropertyId) is int t ? t : 0;
                // Containers (task list, tray frame…) span most of the bar: not obstacles themselves.
                var horizontal = bounds.Width >= bounds.Height;
                var big = horizontal ? r.Width > bounds.Width / 3 : r.Height > bounds.Height / 3;
                var isTray = className.StartsWith("SystemTray", StringComparison.Ordinal) || className is "TrayNotifyWnd" or "TrayClockWClass"
                    || id is "SystemTrayIcon" or "NotificationCenterButton";
                if (isTray && !big)
                    tray = tray.IsEmpty ? r : (horizontal ? (r.Left < tray.Left ? r : tray) : (r.Top < tray.Top ? r : tray));
                if (id == "WidgetsButton") leading = r;
                var button = type is UIA_ButtonControlTypeId or UIA_SplitButtonControlTypeId or UIA_ListItemControlTypeId
                    or UIA_MenuItemControlTypeId or UIA_EditControlTypeId
                    || className.Contains("Button", StringComparison.Ordinal) || className.Contains("Search", StringComparison.Ordinal);
                if (button && !big) obstacles.Add(r);
            }
            return new TaskbarLayout(obstacles, tray, leading);
        }
        catch (Exception e)
        {
            Shell.Debug($"UI Automation failed: {e.GetType().Name} {e.Message}");
            return Unknown;
        }
    }

    private static Rectangle? Bounds(IUIAutomationElement e)
    {
        if (e.GetCurrentPropertyValue(UIA_BoundingRectanglePropertyId) is not double[] { Length: 4 } d) return null;
        if (double.IsInfinity(d[0]) || double.IsNaN(d[0])) return null;
        return new Rectangle((int)d[0], (int)d[1], (int)d[2], (int)d[3]);
    }

    // ---- Minimal UI Automation COM interop (unused slots are placeholders that keep the vtable order) ----

    [ComImport, Guid("ff48dba4-60ef-4201-aa87-54103eef594e")]
    private class CUIAutomation { }

    [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomation
    {
        void CompareElements();
        void CompareRuntimeIds();
        void GetRootElement();
        IUIAutomationElement ElementFromHandle(IntPtr hwnd);
        void ElementFromPoint();
        void GetFocusedElement();
        void GetRootElementBuildCache();
        void ElementFromHandleBuildCache();
        void ElementFromPointBuildCache();
        void GetFocusedElementBuildCache();
        void CreateTreeWalker();
        void get_ControlViewWalker();
        void get_ContentViewWalker();
        void get_RawViewWalker();
        void get_RawViewCondition();
        void get_ControlViewCondition();
        void get_ContentViewCondition();
        void CreateCacheRequest();
        IUIAutomationCondition CreateTrueCondition();
    }

    [ComImport, Guid("352ffba8-0973-437c-a61f-f64cafd81df9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationCondition { }

    [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationElement
    {
        void SetFocus();
        void GetRuntimeId();
        void FindFirst();
        IUIAutomationElementArray FindAll(int scope, IUIAutomationCondition condition);
        void FindFirstBuildCache();
        void FindAllBuildCache();
        void BuildUpdatedCache();
        [return: MarshalAs(UnmanagedType.Struct)] object GetCurrentPropertyValue(int propertyId);
    }

    [ComImport, Guid("14314595-b4bc-4055-95f2-58f2e42c9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationElementArray
    {
        int get_Length();
        IUIAutomationElement GetElement(int index);
    }
}
