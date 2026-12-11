using System.Runtime.InteropServices;
using Cheddar.Core.Display;

namespace Cheddar.Windows.Taskbar;

/// <summary>
/// Experimental: a small layered, topmost tool window drawn over the taskbar with the battery.
/// Windows has no official API for taskbar widgets (deskbands were removed in Windows 11), so this
/// window is positioned next to the notification area and kept above the taskbar with a timer.
/// It hides itself in full-screen apps and while an auto-hide taskbar is hidden.
/// Approach inspired by Smax06/ajazz-mouse-battery-bar (MIT); this is an independent implementation.
/// </summary>
internal sealed class TaskbarWidget : NativeWindow, IDisposable
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private readonly Action _onClick;
    private int? _percent;
    private bool? _charging;
    private int _threshold = 15;
    private WidgetPosition _position;
    private Rectangle _lastBounds;
    private string _lastKey = "";
    private bool _shown;

    /// <param name="onClick">Left click on the widget (opens the main window).</param>
    /// <param name="owner">
    /// Hidden owner window: an owned window is never taken as the process' "main window", so tools that close
    /// an app politely (WM_CLOSE to its main window) close Cheddar's window and not the widget.
    /// </param>
    public TaskbarWidget(Action onClick, IntPtr owner)
    {
        _onClick = onClick;
        CreateHandle(new CreateParams
        {
            Caption = "CheddarTaskbarWidget",
            Style = unchecked((int)WS_POPUP),
            ExStyle = WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE,
            Parent = owner,
        });
        _timer.Tick += (_, _) => Update();
        _timer.Start();
    }

    public void SetState(int? percent, bool? charging, int threshold, WidgetPosition position)
    {
        _percent = percent;
        _charging = charging;
        _threshold = threshold;
        _position = position;
        _lastKey = "";
        Update();
    }

    /// <summary>Repositions and redraws (taskbar moved, DPI or theme changed, Explorer restarted).</summary>
    public void Invalidate()
    {
        _lastKey = "";
        _layoutRead = DateTime.MinValue;
        Update();
    }

    private void Update()
    {
        if (Handle == IntPtr.Zero) return;
        var bar = Shell.PrimaryTaskbar();
        var visible = TaskbarLogic.ShouldShowWidget(true, bar is not null,
            bar is not null && bar.AutoHide && TaskbarLogic.IsTaskbarHidden(bar.Bounds, bar.Monitor),
            Shell.IsFullscreenAppRunning());
        if (!visible || bar is null)
        {
            if (_shown) ShowWindow(Handle, SW_HIDE);
            _shown = false;
            return;
        }

        var layout = Layout(bar);
        var position = TaskbarLogic.EffectivePosition(_position, Shell.StartPositionAvailable());
        // Start of the bar without knowing what is there could cover Start or apps: use the tray side then.
        if (position == WidgetPosition.StartOfTaskbar && layout.IsUnknown) position = WidgetPosition.NextToTray;
        var text = TrayIconRenderer.WidgetText(_percent);
        var size = TaskbarLogic.WidgetSize(bar.Edge, bar.Bounds, bar.Dpi, TrayIconRenderer.MeasureWidgetText(text, bar.Dpi));
        var tray = layout.Tray.IsEmpty ? bar.Tray
            : bar.Tray.IsEmpty ? layout.Tray
            : TaskbarLogic.IsHorizontal(bar.Edge) ? (layout.Tray.Left < bar.Tray.Left ? layout.Tray : bar.Tray)
            : (layout.Tray.Top < bar.Tray.Top ? layout.Tray : bar.Tray);
        var placed = TaskbarLogic.PlaceWidget(bar.Edge, bar.Bounds, tray, layout.Obstacles, size, position,
            layout.LeadingButton, TaskbarLogic.Scale(8, bar.Dpi));
        if (placed is not { } bounds)
        {
            // No free space: hide rather than cover a button (the tray icon and taskbar button still show the battery).
            if (_shown) ShowWindow(Handle, SW_HIDE);
            _shown = false;
            _lastKey = "";
            return;
        }
        var dark = Shell.IsTaskbarDark();
        var key = $"{bounds}|{_percent}|{_charging}|{_threshold}|{dark}|{bar.Dpi}";
        if (key != _lastKey)
        {
            using var bitmap = TrayIconRenderer.RenderWidget(bounds.Size, _percent, _charging, _threshold, dark, TaskbarLogic.IsHorizontal(bar.Edge), bar.Dpi);
            Paint(bitmap, bounds.Location);
            _lastKey = key;
            _lastBounds = bounds;
        }
        // The taskbar is topmost too and comes to the front when clicked: stay above it.
        SetWindowPos(Handle, HWND_TOPMOST, _lastBounds.X, _lastBounds.Y, _lastBounds.Width, _lastBounds.Height,
            SWP_NOACTIVATE | SWP_SHOWWINDOW | SWP_NOSIZE | SWP_NOMOVE);
        _shown = true;
    }

    private TaskbarLayout _layout = TaskbarLayout.Unknown;
    private DateTime _layoutRead = DateTime.MinValue;
    private int _readingLayout;

    /// <summary>
    /// Taskbar buttons from UI Automation, refreshed in the background every 2 s (it is a cross-process query,
    /// too slow for the UI thread). The last result is used meanwhile.
    /// </summary>
    private TaskbarLayout Layout(Shell.TaskbarInfo bar)
    {
        if (DateTime.UtcNow - _layoutRead > TimeSpan.FromSeconds(2) && Interlocked.Exchange(ref _readingLayout, 1) == 0)
        {
            _layoutRead = DateTime.UtcNow;
            var handle = bar.Handle;
            var bounds = bar.Bounds;
            Task.Run(() =>
            {
                try
                {
                    var layout = TaskbarLayout.Read(handle, bounds);
                    _layout = layout;
                    Shell.Debug($"widget layout: {layout.Obstacles.Count} buttons, tray {layout.Tray}, leading {layout.LeadingButton}");
                }
                finally
                {
                    Interlocked.Exchange(ref _readingLayout, 0);
                }
            });
        }
        return _layout;
    }

    private void Paint(Bitmap bitmap, Point location)
    {
        var screen = GetDC(IntPtr.Zero);
        var memory = CreateCompatibleDC(screen);
        var hbitmap = bitmap.GetHbitmap(Color.FromArgb(0));
        var old = SelectObject(memory, hbitmap);
        try
        {
            var size = new SIZE { cx = bitmap.Width, cy = bitmap.Height };
            var source = new POINT();
            var position = new POINT { x = location.X, y = location.Y };
            var blend = new BLENDFUNCTION { BlendOp = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
            UpdateLayeredWindow(Handle, screen, ref position, ref size, memory, ref source, 0, ref blend, ULW_ALPHA);
        }
        finally
        {
            SelectObject(memory, old);
            DeleteObject(hbitmap);
            DeleteDC(memory);
            ReleaseDC(IntPtr.Zero, screen);
        }
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WM_CLOSE:
                return; // Only Cheddar removes the widget (Preferences or exit).
            case WM_MOUSEACTIVATE:
                m.Result = (IntPtr)MA_NOACTIVATE;
                return;
            case WM_LBUTTONUP:
                _onClick();
                return;
            case WM_SETCURSOR:
                Cursor.Current = Cursors.Hand;
                m.Result = (IntPtr)1;
                return;
        }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        _timer.Dispose();
        if (Handle != IntPtr.Zero) DestroyHandle();
    }

    // ---- Win32 ----

    private const uint WS_POPUP = 0x80000000;
    private const int WS_EX_LAYERED = 0x80000;
    private const int WS_EX_TOOLWINDOW = 0x80;
    private const int WS_EX_TOPMOST = 0x8;
    private const int WS_EX_NOACTIVATE = 0x8000000;
    private const int SW_HIDE = 0;
    private const int ULW_ALPHA = 2;
    private const uint SWP_NOSIZE = 0x1;
    private const uint SWP_NOMOVE = 0x2;
    private const uint SWP_NOACTIVATE = 0x10;
    private const uint SWP_SHOWWINDOW = 0x40;
    private const int WM_CLOSE = 0x10;
    private const int WM_SETCURSOR = 0x20;
    private const int WM_MOUSEACTIVATE = 0x21;
    private const int WM_LBUTTONUP = 0x202;
    private const int MA_NOACTIVATE = 3;
    private static readonly IntPtr HWND_TOPMOST = new(-1);

    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int x, y; }
    [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int cx, cy; }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BLENDFUNCTION
    {
        public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat;
    }

    [DllImport("user32.dll")] private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int command);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
}
