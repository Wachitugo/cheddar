using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Cheddar.Core.Display;
using Cheddar.Windows.UI;

namespace Cheddar.Windows.Taskbar;

/// <summary>
/// Shows the battery on every screen, on the taskbar or floating, so it is visible without hovering over the
/// tray icon, like the macOS menu bar.
/// </summary>
/// <remarks>
/// Windows can't put text next to a tray icon, so each badge is a window of its own (<see cref="TaskbarBadge"/>).
/// Every 400 ms the taskbars are looked up again (<c>Shell_TrayWnd</c> plus one <c>Shell_SecondaryTrayWnd</c> per
/// extra screen): badges come and go when screens are plugged in or Explorer restarts, and follow the taskbar if it
/// moves or resizes.
/// </remarks>
internal sealed class TaskbarBadges : IDisposable
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 400 };
    private readonly Dictionary<IntPtr, TaskbarBadge> _badges = [];
    private WidgetContent? _content;
    private string _tooltip = "";
    private bool _allScreens = true;
    private WidgetSpot _spot;
    private bool _dark;
    private DateTime _darkRead = DateTime.MinValue;

    /// <summary>A badge was clicked with this button.</summary>
    public event Action<MouseButtons>? Clicked;

    /// <summary>The user dragged the widget to another place.</summary>
    public event Action<WidgetSpot>? Moved;

    public TaskbarBadges()
    {
        _timer.Tick += (_, _) => Sync();
    }

    /// <summary>Updates what the badges show; <c>null</c> hides them (turned off, or no mouse).</summary>
    /// <param name="allScreens"><c>false</c> = only on the main screen's taskbar.</param>
    public void SetContent(WidgetContent? content, string tooltip, bool allScreens, WidgetSpot spot)
    {
        _content = content;
        _tooltip = tooltip;
        _allScreens = allScreens;
        _spot = spot;
        if (content is null) _timer.Stop();
        else _timer.Start();
        Sync();
    }

    /// <summary>Theme, DPI or displays changed, or Explorer restarted: read the taskbars again right away.</summary>
    public void Invalidate()
    {
        _darkRead = DateTime.MinValue;
        foreach (var badge in _badges.Values) badge.Refresh(layout: true);
        Sync();
    }

    private void Sync()
    {
        var bars = new List<(IntPtr Handle, bool Primary)>();
        if (_content is not null)
        {
            var primary = FindWindow("Shell_TrayWnd", null);
            if (primary != IntPtr.Zero) bars.Add((primary, true));
            var secondary = IntPtr.Zero;
            while (_allScreens && (secondary = FindWindowEx(IntPtr.Zero, secondary, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
                bars.Add((secondary, false));
        }

        foreach (var gone in _badges.Keys.Where(h => bars.All(b => b.Handle != h)).ToList())
        {
            _badges[gone].Dispose();
            _badges.Remove(gone);
        }
        if (bars.Count == 0) return;

        // It samples screen pixels: too slow for every tick.
        if (DateTime.UtcNow - _darkRead > TimeSpan.FromSeconds(2))
        {
            _darkRead = DateTime.UtcNow;
            _dark = Shell.IsTaskbarDark();
        }
        var guest = GuestScreen(bars.Select(b => b.Handle));
        foreach (var (handle, primary) in bars)
        {
            if (!_badges.TryGetValue(handle, out var badge))
            {
                badge = new TaskbarBadge(handle, primary);
                badge.Clicked += button => Clicked?.Invoke(button);
                badge.Dropped += OnDropped;
                _badges[handle] = badge;
            }
            badge.Place(_content!.Value, _tooltip, _dark, _spot, primary ? guest : null);
        }
    }

    /// <summary>
    /// The screen where the widget was dropped, when it has no widget of its own ("On every screen" is off, or Windows
    /// shows no taskbar there): the main one goes to it. <c>null</c> = every widget stays on its screen.
    /// </summary>
    private Screen? GuestScreen(IEnumerable<IntPtr> bars)
    {
        if (_spot.Position != WidgetPosition.FreeOnScreen || _spot.Screen.Length == 0) return null;
        // Unplugged: back to the main screen until it returns.
        var screen = Screen.AllScreens.FirstOrDefault(s => s.DeviceName == _spot.Screen);
        return screen is null || bars.Any(b => Screen.FromHandle(b).DeviceName == screen.DeviceName) ? null : screen;
    }

    /// <summary>Over a taskbar it stays on the taskbar; anywhere else it floats there.</summary>
    private void OnDropped(Rectangle bounds, Point cursor)
    {
        foreach (var badge in _badges.Values)
        {
            if (badge.BarBounds is not { } bar || !bar.Contains(cursor)) continue;
            var (along, across) = WidgetPlacement.Fractions(bar, bounds);
            Move(_spot with { Position = WidgetPosition.FreeOnTaskbar, X = bar.Width >= bar.Height ? along : across });
            return;
        }
        var screen = Screen.FromPoint(cursor);
        var (x, y) = WidgetPlacement.Fractions(screen.WorkingArea, bounds);
        Move(_spot with { Position = WidgetPosition.FreeOnScreen, X = x, Y = y, Screen = screen.DeviceName });
    }

    /// <summary>Stays there right away: the settings are saved on another thread and come back later.</summary>
    private void Move(WidgetSpot spot)
    {
        _spot = spot;
        Sync();
        Moved?.Invoke(spot);
    }

    public void Dispose()
    {
        _timer.Dispose();
        foreach (var badge in _badges.Values) badge.Dispose();
        _badges.Clear();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string className, string? windowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string? windowName);
}

/// <summary>Where the user wants the widget.</summary>
/// <param name="X">Dragged position, 0…1 along the taskbar or of the screen's width.</param>
/// <param name="Y">Dragged position, 0…1 of the screen's height.</param>
/// <param name="Locked">It can't be dragged.</param>
/// <param name="Screen">Device name of the screen where it was dropped, only for <see cref="WidgetPosition.FreeOnScreen"/>.</param>
internal readonly record struct WidgetSpot(WidgetPosition Position, double X, double Y, bool Locked, string Screen);

/// <summary>
/// The widget of one screen: a transparent window (layered, per-pixel alpha), always on top, that never takes focus
/// or shows up in Alt+Tab. It can be dragged anywhere. On the taskbar it never covers a button: without free space it
/// hides, and so it does while the taskbar is auto-hidden. It also hides while that screen runs something full screen.
/// </summary>
internal sealed class TaskbarBadge : Form
{
    /// <summary>
    /// Width (at 100 %) kept free for the clock and bell of secondary taskbars until UI Automation says where they
    /// are: they have no window of their own to measure (~100 px plus room for longer time formats).
    /// </summary>
    private const int SecondaryClockWidth = 120;
    private const int FloatingMargin = 12;
    /// <summary>Ticks (400 ms) a new place, or a reason to hide, has to last.</summary>
    private const int SettleTicks = 3;

    private readonly IntPtr _bar;
    private readonly bool _primary;
    private readonly ToolTip _tip = new() { ShowAlways = true, InitialDelay = 400 };
    private WidgetContent _content;
    /// <summary>What fits: the content, or only its number on a full taskbar.</summary>
    private WidgetContent _shown;
    private string _tooltip = "";
    private readonly Motion _hover;
    private readonly Motion _alpha;
    /// <summary>0 = where it was, 1 = at its place.</summary>
    private readonly Motion _slide;
    private Point _from;
    private bool _leaving;
    private bool _dirty = true;
    private bool _dark;
    private Rectangle _target;
    private float _scale = 1;
    private WidgetSpot _spot;
    /// <summary>Another screen where it floats; <c>null</c> = the one of its taskbar.</summary>
    private Screen? _guest;
    private bool _horizontal = true;
    private Point? _pressed;
    private Point _grip;
    private bool _dragging;
    private int _hideTicks;
    private int _moveTicks;
    private Rectangle _next;
    private volatile TaskbarLayout _layout = TaskbarLayout.Unknown;
    private DateTime _layoutRead = DateTime.MinValue;
    private int _readingLayout;

    public event Action<MouseButtons>? Clicked;

    /// <summary>Dropped after dragging: its rectangle and the cursor, in screen pixels.</summary>
    public event Action<Rectangle, Point>? Dropped;

    public TaskbarBadge(IntPtr bar, bool primary)
    {
        _bar = bar;
        _primary = primary;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        _hover = new Motion(this, 160, 0, Frame);
        _slide = new Motion(this, 320, 1, Frame, moves: true);
        _alpha = new Motion(this, 220, 0, () =>
        {
            Frame();
            if (_leaving && _alpha!.Value <= 0) Hide();
        });
        Text = primary ? "CheddarTaskbarWidget" : "CheddarTaskbarWidget2"; // CI looks for the first one by name.
    }

    public void Place(WidgetContent content, string tooltip, bool dark, WidgetSpot spot, Screen? guest)
    {
        _guest = guest;
        if (!Equals(content, _content) || dark != _dark)
        {
            _content = content;
            _dark = dark;
            _dirty = true;
        }
        if (spot != _spot)
        {
            _spot = spot;
            _dirty = true;
        }
        if (tooltip != _tooltip)
        {
            _tooltip = tooltip;
            _tip.SetToolTip(this, tooltip);
        }
        Place();
    }

    /// <summary>Redraws on the next tick; with <paramref name="layout"/>, also reads the taskbar buttons again.</summary>
    public void Refresh(bool layout)
    {
        _dirty = true;
        if (layout) _layoutRead = DateTime.MinValue;
    }

    /// <summary>The taskbar of this screen, or <c>null</c> when it is gone.</summary>
    public Rectangle? BarBounds =>
        IsWindow(_bar) && GetWindowRect(_bar, out var b) ? Rectangle.FromLTRB(b.Left, b.Top, b.Right, b.Bottom) : null;

    private bool Floating => WidgetPlacement.IsFloating(_spot.Position);

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            // Owned by the taskbar: Windows always keeps an owned window above its owner, so the taskbar can't cover
            // the widget for an instant when it comes to the front. It also means the widget is never taken as the
            // process' "main window" (tools that close an app politely close Cheddar's window instead).
            cp.Parent = _bar;
            cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
            return cp;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_CLOSE) return; // Only Cheddar removes the badge (Preferences or exit).
        if (m.Msg == WM_MOUSEACTIVATE)
        {
            m.Result = MA_NOACTIVATE;
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hover.To(1);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover.To(0);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        _pressed = Cursor.Position;
        _grip = new Point(Cursor.Position.X - Bounds.X, Cursor.Position.Y - Bounds.Y);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_pressed is not { } start || _spot.Locked) return;
        var now = Cursor.Position;
        if (!_dragging)
        {
            var threshold = SystemInformation.DragSize;
            if (Math.Abs(now.X - start.X) <= threshold.Width && Math.Abs(now.Y - start.Y) <= threshold.Height) return;
            _dragging = true;
            _tip.Active = false;
            Cursor = Cursors.SizeAll;
            // The floating look while it is in the air: it reads over any window.
            var size = WidgetRenderer.Floating(_content, _scale);
            _grip = new Point(Math.Clamp(_grip.X, 0, size.Width), Math.Clamp(_grip.Y, 0, size.Height));
            Bounds = new Rectangle(now.X - _grip.X, now.Y - _grip.Y, size.Width, size.Height);
            Draw(Bounds, floating: true, alpha: 1);
        }
        Location = new Point(now.X - _grip.X, now.Y - _grip.Y);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _pressed = null;
        if (_dragging)
        {
            var bounds = Bounds;
            EndDrag();
            Dropped?.Invoke(bounds, Cursor.Position);
            return;
        }
        if (e.Button is MouseButtons.Left or MouseButtons.Right) Clicked?.Invoke(e.Button);
    }

    /// <summary>Another window took the mouse halfway (Alt+Tab, a UAC prompt…): the widget goes back to its place.</summary>
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        // With the button already up this is the normal end of the drag: OnMouseUp handles it.
        if (Capture || MouseButtons == MouseButtons.None) return;
        _pressed = null;
        if (_dragging) EndDrag();
    }

    private void EndDrag()
    {
        _dragging = false;
        _tip.Active = true;
        Cursor = Cursors.Default;
        _dirty = true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }

    // ---- Position ----

    /// <summary>
    /// Works out where the badge goes, redraws it if needed and keeps it above the taskbar. Tray icons that come and
    /// go, the task switcher or a half-read taskbar change the answer for an instant: hiding or moving waits until
    /// it repeats, so the badge doesn't blink.
    /// </summary>
    private void Place()
    {
        // Explorer restarted: Windows destroyed this window along with its taskbar, and the next Sync replaces it.
        if (IsDisposed || _dragging || !IsWindow(_bar)) return;
        if (Locate(_content) is not { } bounds)
        {
            if (Visible && !_leaving && ++_hideTicks >= SettleTicks)
            {
                Shell.Debug("badge hidden: no room, or the taskbar isn't in sight");
                _leaving = true;
                _alpha.To(0);
            }
            return;
        }
        _hideTicks = 0;

        if (Visible && !_dirty && bounds != _target)
        {
            if (bounds != _next)
            {
                _next = bounds;
                _moveTicks = 0;
            }
            if (++_moveTicks < SettleTicks) bounds = _target;
        }
        var appearing = !Visible || _leaving;
        if (_dirty || bounds != _target || appearing || (!_slide.Running && Bounds != bounds))
        {
            var glide = Visible && !_leaving && bounds.Location != Bounds.Location;
            _from = glide ? Bounds.Location : bounds.Location;
            _target = bounds;
            _dirty = false;
            _slide.Jump(glide ? 0 : 1);
            _slide.To(1);
        }
        _leaving = false;
        if (!Visible) Show();
        _alpha.To(1);
        KeepOnTop();
    }

    /// <summary>Safety net: puts the badge above the taskbar again if it ever ends up below.</summary>
    public void KeepOnTop()
    {
        if (IsDisposed || !Visible || !IsHandleCreated || !IsWindow(_bar)) return;
        // WinForms gives windows without a taskbar button an owner of its own when it shows them.
        if (GetWindow(Handle, GW_OWNER) != _bar) SetWindowLongPtr(Handle, GWLP_HWNDPARENT, _bar);
        for (var h = GetWindow(_bar, GW_HWNDPREV); h != IntPtr.Zero; h = GetWindow(h, GW_HWNDPREV))
            if (h == Handle) return;
        SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
    }

    /// <summary>Rectangle in physical pixels, or <c>null</c> when it must hide.</summary>
    private Rectangle? Locate(WidgetContent content)
    {
        if (!IsWindow(_bar) || !IsWindowVisible(_bar) || !GetWindowRect(_bar, out var b)) return null;
        var barRect = Rectangle.FromLTRB(b.Left, b.Top, b.Right, b.Bottom);
        var home = _guest ?? Screen.FromHandle(_bar);
        var screen = home.Bounds;
        if (_guest is null ? CoveredByFullScreen(_bar, screen) : ForegroundFullScreen(screen)) return null;

        var scale = (_guest is null ? GetDpiForWindow(_bar) : DpiOf(screen)) / 96f;
        if (scale <= 0) scale = 1;
        if (scale != _scale)
        {
            _scale = scale;
            _dirty = true;
        }
        _shown = Floating ? content : _shown;
        if (Floating)
            return WidgetPlacement.Floating(home.WorkingArea, WidgetRenderer.Floating(content, scale), _spot.Position,
                (int)Math.Round(FloatingMargin * scale), _spot.X, _spot.Y);

        var visible = Rectangle.Intersect(barRect, screen);
        var horizontal = _horizontal = barRect.Width >= barRect.Height;
        // Auto-hidden (or sliding) taskbar: only show the badge while the taskbar is fully on screen.
        if (horizontal ? visible.Height < barRect.Height - 1 : visible.Width < barRect.Width - 1) return null;

        var layout = ReadLayout(barRect);
        // Without knowing what is on the bar, any other spot could cover Start or apps: use the tray side then.
        var position = layout.IsUnknown ? WidgetPosition.NextToTray
            : TaskbarLogic.EffectivePosition(_spot.Position, Shell.StartPositionAvailable());
        var edge = TaskbarLogic.InferEdge(barRect, screen);
        var tray = Tray(barRect, horizontal, layout.Tray, scale);

        // A full taskbar: rather than vanishing every time an app opens, it takes less room (no margin, then only the
        // number) and, as a last resort, the nearest free gap.
        var compact = content with { Look = content.Look with { Style = WidgetStyle.NumberOnly } };
        foreach (var place in new[] { position, WidgetPosition.FreeOnTaskbar })
            foreach (var (fit, margin) in new[] { (content, (int)Math.Round(4 * scale)), (content, 1), (compact, 1) })
            {
                var size = WidgetRenderer.OnTaskbar(fit, barRect.Size, horizontal, scale);
                var fraction = position == WidgetPosition.FreeOnTaskbar ? _spot.X : position == WidgetPosition.StartOfTaskbar ? 0 : 1;
                if (WidgetPlacement.OnTaskbar(edge, barRect, tray, layout.Obstacles, size, place, layout.LeadingButton, margin, fraction) is not { } bounds) continue;
                if (!Equals(_shown, fit))
                {
                    _shown = fit;
                    _dirty = true;
                }
                return bounds;
            }
        return null;
    }

    /// <summary>The notification area (main taskbar) or the clock (the others), where the badge ends.</summary>
    private Rectangle Tray(Rectangle bar, bool horizontal, Rectangle fromLayout, float scale)
    {
        var tray = fromLayout;
        if (_primary)
        {
            var notify = FindWindowEx(_bar, IntPtr.Zero, "TrayNotifyWnd", null);
            if (notify != IntPtr.Zero && GetWindowRect(notify, out var n) && n.Right > n.Left && n.Bottom > n.Top)
            {
                var rect = Rectangle.FromLTRB(n.Left, n.Top, n.Right, n.Bottom);
                // The two can differ for a moment while icons come and go: keep clear of both.
                if (tray.IsEmpty || (horizontal ? rect.Left < tray.Left : rect.Top < tray.Top)) tray = rect;
            }
        }
        else if (tray.IsEmpty)
        {
            var clock = (int)Math.Round(SecondaryClockWidth * scale);
            tray = horizontal ? new Rectangle(bar.Right - clock, bar.Top, clock, bar.Height)
                : new Rectangle(bar.Left, bar.Bottom - clock, bar.Width, clock);
        }
        return tray;
    }

    /// <summary>
    /// Taskbar buttons from UI Automation, refreshed in the background every 2 s (it is a cross-process query,
    /// too slow for the UI thread). The last result is used meanwhile.
    /// </summary>
    private TaskbarLayout ReadLayout(Rectangle bounds)
    {
        if (DateTime.UtcNow - _layoutRead > TimeSpan.FromSeconds(2) && Interlocked.Exchange(ref _readingLayout, 1) == 0)
        {
            _layoutRead = DateTime.UtcNow;
            Task.Run(() =>
            {
                try
                {
                    var layout = TaskbarLayout.Read(_bar, bounds);
                    _layout = layout;
                    Shell.Debug($"badge layout ({(_primary ? "main" : "secondary")}): {layout.Obstacles.Count} buttons, tray {layout.Tray}, leading {layout.LeadingButton}");
                }
                finally
                {
                    Interlocked.Exchange(ref _readingLayout, 0);
                }
            });
        }
        return _layout;
    }

    /// <summary>
    /// A game, video or presentation fills this screen above its taskbar, so the taskbar isn't visible and neither
    /// should the badge be. Walks the windows above the taskbar in z-order: the full-screen one isn't necessarily
    /// the active window (a video on one screen while you work on another).
    /// </summary>
    private static bool CoveredByFullScreen(IntPtr bar, Rectangle screen)
    {
        if (SHQueryUserNotificationState(out var state) == 0 && state is QUNS_RUNNING_D3D_FULL_SCREEN or QUNS_PRESENTATION_MODE)
            return true;
        var self = (uint)Environment.ProcessId;
        GetWindowThreadProcessId(bar, out var explorer);
        for (var h = GetWindow(bar, GW_HWNDPREV); h != IntPtr.Zero; h = GetWindow(h, GW_HWNDPREV))
        {
            if (!IsWindowVisible(h) || IsIconic(h)) continue;
            GetWindowThreadProcessId(h, out var pid);
            if (pid == self || pid == explorer) continue;
            // Click-through overlays (handwriting canvas, GPU overlays) cover the screen but hide nothing.
            if ((GetWindowLong(h, GWL_EXSTYLE) & WS_EX_TRANSPARENT) != 0) continue;
            // Cloaked windows (suspended or hidden Store apps) are "visible" but not drawn.
            if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out var cloaked, sizeof(int)) == 0 && cloaked != 0) continue;
            if (!GetWindowRect(h, out var r)) continue;
            if (r.Left <= screen.Left && r.Top <= screen.Top && r.Right >= screen.Right && r.Bottom >= screen.Bottom && !IsShellPanel(pid)) return true;
        }
        return false;
    }

    /// <summary>
    /// The same on a screen without a widget of its own, where there may be no taskbar to compare with: the active
    /// window fills it. A maximized window isn't full screen, although it covers a screen without a taskbar.
    /// </summary>
    private static bool ForegroundFullScreen(Rectangle screen)
    {
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero || IsZoomed(h) || !GetWindowRect(h, out var r)) return false;
        GetWindowThreadProcessId(h, out var pid);
        GetWindowThreadProcessId(GetShellWindow(), out var explorer);
        return pid != (uint)Environment.ProcessId && pid != explorer && !IsShellPanel(pid)
            && r.Left <= screen.Left && r.Top <= screen.Top && r.Right >= screen.Right && r.Bottom >= screen.Bottom;
    }

    private static uint DpiOf(Rectangle screen)
    {
        var center = new POINT(screen.Left + screen.Width / 2, screen.Top + screen.Height / 2);
        return GetDpiForMonitor(MonitorFromPoint(center, MONITOR_DEFAULTTONEAREST), MDT_EFFECTIVE_DPI, out var dpi, out _) == 0 ? dpi : 96;
    }

    /// <summary>Start, Search and the notification panels use full-screen windows but leave the taskbar in sight.</summary>
    private static bool IsShellPanel(uint pid)
    {
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById((int)pid);
            return process.ProcessName is "StartMenuExperienceHost" or "SearchHost" or "SearchApp" or "ShellExperienceHost" or "ShellHost" or "TextInputHost";
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    // ---- Drawing ----

    /// <summary>Draws the badge at its place, or on its way there.</summary>
    private void Frame()
    {
        if (_dragging || IsDisposed || !IsWindow(_bar) || _target.Width <= 0) return;
        var t = _slide.Value;
        var at = new Point((int)Math.Round(_from.X + (_target.X - _from.X) * t), (int)Math.Round(_from.Y + (_target.Y - _from.Y) * t));
        Draw(new Rectangle(at, _target.Size), Floating, _alpha.Value);
    }

    private void Draw(Rectangle bounds, bool floating, float alpha)
    {
        using var bitmap = WidgetRenderer.Render(bounds.Size, _dragging ? _content : _shown, _dark, _scale, _dragging ? 0 : _hover.Value, floating, _horizontal);
        // Bounds first: WinForms doesn't notice when UpdateLayeredWindow is the one that moves the window.
        if (Bounds != bounds) Bounds = bounds;
        Present(bitmap, bounds, alpha);
    }

    /// <summary>Copies the (premultiplied alpha) bitmap into the layered window.</summary>
    private void Present(Bitmap bitmap, Rectangle bounds, float alpha)
    {
        var screenDc = GetDC(IntPtr.Zero);
        var memDc = CreateCompatibleDC(screenDc);
        var hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
        var old = SelectObject(memDc, hBitmap);
        try
        {
            var size = new SIZE(bounds.Width, bounds.Height);
            var source = new POINT(0, 0);
            var dest = new POINT(bounds.Left, bounds.Top);
            var blend = new BLENDFUNCTION { BlendOp = AC_SRC_OVER, SourceConstantAlpha = (byte)Math.Clamp(alpha * 255, 0, 255), AlphaFormat = AC_SRC_ALPHA };
            UpdateLayeredWindow(Handle, screenDc, ref dest, ref size, memDc, ref source, 0, ref blend, ULW_ALPHA);
        }
        finally
        {
            SelectObject(memDc, old);
            DeleteObject(hBitmap);
            DeleteDC(memDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    // ---- Win32 ----

    private const int WS_EX_LAYERED = 0x00080000;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WS_EX_TOPMOST = 0x00000008;
    private const int WM_MOUSEACTIVATE = 0x0021;
    private const int WM_CLOSE = 0x0010;
    private static readonly IntPtr MA_NOACTIVATE = 3;
    private static readonly IntPtr HWND_TOPMOST = -1;
    private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOACTIVATE = 0x0010, SWP_NOOWNERZORDER = 0x0200;
    private const int ULW_ALPHA = 2;
    private const byte AC_SRC_OVER = 0, AC_SRC_ALPHA = 1;
    private const int QUNS_RUNNING_D3D_FULL_SCREEN = 3, QUNS_PRESENTATION_MODE = 4;
    private const uint GW_HWNDPREV = 3, GW_OWNER = 4;
    private const int GWLP_HWNDPARENT = -8;
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int DWMWA_CLOAKED = 14;
    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private const int MDT_EFFECTIVE_DPI = 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct POINT(int x, int y) { public readonly int X = x, Y = y; }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct SIZE(int cx, int cy) { public readonly int Cx = cx, Cy = cy; }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string? windowName);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hwnd, uint command);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT point, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int state);

    [DllImport("user32.dll")]
    private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
        IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr obj);
}
