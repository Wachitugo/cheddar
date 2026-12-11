using System.Diagnostics;
using Cheddar.Core;
using Cheddar.Core.Updates;
using Cheddar.Windows.UI;

namespace Cheddar.Windows;

/// <summary>
/// Cheddar's app context: tray icon with the battery, the main window, low-battery alerts and update checks.
/// The tray menu is short (Open Cheddar, update, Refresh now, Exit); everything else lives in <see cref="MainForm"/>.
/// </summary>
public sealed class TrayApp : ApplicationContext
{
    public const string RepositoryUrl = "https://github.com/Wachitugo/cheddar";

    private readonly AppSettings _settings = AppSettings.Load();
    private readonly DeviceManager _devices;
    private readonly NotifyIcon _tray;
    private readonly ContextMenuStrip _menu = new();
    private readonly Control _ui = new();
    private readonly System.Windows.Forms.Timer _refreshTimer = new();
    private readonly System.Windows.Forms.Timer _updateTimer = new();
    private readonly DeviceChangeWindow _deviceWindow;
    private readonly HashSet<string> _lowNotified = [];
    private ReleaseInfo? _availableUpdate;
    private bool _lastBalloonIsUpdate;
    private Icon? _currentIcon;
    private volatile bool _firstReadDone;

    private MainForm? _main;
    private MeasureDpiForm? _dpiForm;
    private MeasurePollingForm? _pollingForm;

    /// <summary>The running tray context, so <see cref="Program.Restart"/> can close it cleanly.</summary>
    public static TrayApp? Current { get; private set; }

    internal AppSettings Settings => _settings;
    internal DeviceManager Devices => _devices;
    internal ReleaseInfo? AvailableUpdate => _availableUpdate;

    /// <param name="showWindow"><c>false</c> with <c>--background</c> (start with Windows): only the tray icon.</param>
    /// <param name="splash">Show the animated splash before the window.</param>
    public TrayApp(bool showWindow, bool splash)
    {
        Current = this;
        _ui.CreateControl();
        _devices = new DeviceManager(_settings.IncludeExperimental);
        _devices.Changed += () => OnUi(RenderAll);
        _devices.ReadingReceived += (mouse, reading) => OnUi(() => CheckLowBattery(mouse, reading));

        _tray = new NotifyIcon { Text = "Cheddar", ContextMenuStrip = _menu, Visible = _settings.ShowTrayIcon };
        _tray.MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) ShowMainWindow();
        };
        _tray.BalloonTipClicked += (_, _) =>
        {
            if (_lastBalloonIsUpdate && _availableUpdate is not null) ShowUpdateWindow(_availableUpdate);
            else ShowMainWindow();
        };
        _menu.Opening += (_, _) => BuildMenu();
        BuildMenu();
        RenderIcon();

        _refreshTimer.Tick += (_, _) => RefreshInBackground(redetect: false);
        ApplyRefreshInterval();

        _deviceWindow = new DeviceChangeWindow(() => RefreshInBackground(redetect: true), () => OnUi(ShowMainWindow));

        _updateTimer.Interval = 10_000; // primer chequeo a los 10 s
        _updateTimer.Tick += (_, _) =>
        {
            _updateTimer.Interval = (int)TimeSpan.FromHours(24).TotalMilliseconds;
            if (_settings.CheckForUpdates) _ = CheckForUpdatesAsync(manual: false);
        };
        _updateTimer.Start();

        RefreshInBackground(redetect: true);

        if (!showWindow) return;
        if (splash && _settings.ShowSplash)
        {
            var form = new SplashForm(() => _firstReadDone);
            form.Revealing += () => OnUi(ShowMainWindow);
            form.Show();
        }
        else
        {
            ShowMainWindow();
        }
    }

    // ---- Lecturas ----

    private int _busy;

    private void RefreshInBackground(bool redetect)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        Task.Run(() =>
        {
            try
            {
                if (redetect) _devices.Rebuild();
                else _devices.Refresh();
            }
            catch
            {
                // A failing driver must not kill the refresh loop.
            }
            finally
            {
                _firstReadDone = true;
                Interlocked.Exchange(ref _busy, 0);
            }
        });
    }

    internal void RefreshNow() => RefreshInBackground(redetect: true);

    private void ApplyRefreshInterval()
    {
        _refreshTimer.Stop();
        _refreshTimer.Interval = Math.Max(10, _settings.RefreshSeconds) * 1000;
        _refreshTimer.Start();
    }

    private void CheckLowBattery(DetectedMouse mouse, BatteryReading reading)
    {
        if (reading.Percent > _settings.LowBatteryThreshold)
        {
            _lowNotified.Remove(mouse.Id);
            return;
        }
        if (!_settings.LowBatteryNotification || reading.Charging == true || !_lowNotified.Add(mouse.Id)) return;
        _lastBalloonIsUpdate = false;
        ShowBalloon(8000, L.T("Low battery"), L.T("{0}: {1} % left. Plug it in to charge.", reading.DeviceName ?? mouse.Name, reading.Percent), ToolTipIcon.Warning);
    }

    /// <summary>Balloons need a visible tray icon: when it is hidden, it is shown just for the notification.</summary>
    private void ShowBalloon(int timeout, string title, string text, ToolTipIcon icon)
    {
        if (!_tray.Visible)
        {
            _tray.Visible = true;
            void Hide(object? sender, EventArgs e)
            {
                _tray.BalloonTipClosed -= Hide;
                _tray.Visible = _settings.ShowTrayIcon;
            }
            _tray.BalloonTipClosed += Hide;
        }
        _tray.ShowBalloonTip(timeout, title, text, icon);
    }

    // ---- Interfaz ----

    private void OnUi(Action action)
    {
        if (_ui.IsDisposed) return;
        if (_ui.InvokeRequired) _ui.BeginInvoke(action);
        else action();
    }

    private void RenderAll()
    {
        RenderIcon();
        _main?.RefreshDevices();
    }

    private void RenderIcon()
    {
        var primary = _devices.PrimaryMouse(_settings.PrimaryMouseId);
        var state = primary is null ? null : _devices.State(primary.Id);
        var size = SystemInformation.SmallIconSize.Width;
        var icon = TrayIconRenderer.Render(state?.Percent, _settings.LowBatteryThreshold, _settings.ShowPercentInIcon,
            state?.Stale == true, TrayIconRenderer.IsTaskbarDark(), Math.Max(16, size));
        _tray.Icon = icon;
        _currentIcon?.Dispose();
        _currentIcon = icon;
        _tray.Text = Truncate(Tooltip(), 127);
    }

    private string Tooltip()
    {
        var mice = _devices.Mice;
        if (mice.Count == 0) return L.T("Cheddar · no supported mouse found");
        var lines = mice.Select(m =>
        {
            var s = _devices.State(m.Id);
            var pct = s?.Percent is { } p ? $"{p} %" : "--";
            var charging = s?.Charging == true ? " ⚡" : "";
            return $"{m.DisplayName(s)}: {pct}{charging}";
        });
        return "Cheddar\n" + string.Join("\n", lines);
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

    private void BuildMenu()
    {
        _menu.Items.Clear();
        var open = new ToolStripMenuItem(L.T("Open Cheddar")) { Font = new Font(_menu.Font, FontStyle.Bold) };
        open.Click += (_, _) => ShowMainWindow();
        _menu.Items.Add(open);
        if (_availableUpdate is { } update)
        {
            var item = new ToolStripMenuItem(L.T("🎉 Update available: v{0}", update.Version));
            item.Click += (_, _) => ShowUpdateWindow(update);
            _menu.Items.Add(item);
        }
        _menu.Items.Add(new ToolStripSeparator());
        Add(L.T("Refresh now"), RefreshNow);
        _menu.Items.Add(new ToolStripSeparator());
        Add(L.T("Exit"), Quit);

        void Add(string text, Action action)
        {
            var item = new ToolStripMenuItem(text);
            item.Click += (_, _) => action();
            _menu.Items.Add(item);
        }
    }

    public static void Open(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { /* sin navegador predeterminado */ }
    }

    // ---- Ventanas ----

    internal void ShowMainWindow()
    {
        if (_main is null || _main.IsDisposed) _main = new MainForm(this);
        if (!_main.Visible) _main.Show();
        if (_main.WindowState == FormWindowState.Minimized) _main.WindowState = FormWindowState.Normal;
        _main.Activate();
        _main.BringToFront();
        NativeMethods.SetForegroundWindow(_main.Handle);
    }

    internal void HideMainWindow()
    {
        if (_main is null) return;
        _main.Hide();
        if (!_settings.TrayHintShown && _settings.ShowTrayIcon)
        {
            _settings.TrayHintShown = true;
            _settings.Save();
            _lastBalloonIsUpdate = false;
            ShowBalloon(6000, L.T("Cheddar is still running"),
                L.T("It keeps watching your mouse's battery from the tray. You can change this in Preferences."), ToolTipIcon.Info);
        }
    }

    private static void Show<T>(ref T? form, Func<T> create) where T : Form
    {
        if (form is null || form.IsDisposed) form = create();
        form.Show();
        if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
        form.Activate();
    }

    internal void ShowDpiWindow() => Show(ref _dpiForm, () => new MeasureDpiForm());
    internal void ShowPollingWindow() => Show(ref _pollingForm, () => new MeasurePollingForm());

    internal void SettingsChanged()
    {
        _settings.Save();
        ApplyRefreshInterval();
        _tray.Visible = _settings.ShowTrayIcon;
        if (_devices.IncludeExperimental != _settings.IncludeExperimental)
        {
            _devices.IncludeExperimental = _settings.IncludeExperimental;
            RefreshInBackground(redetect: true);
        }
        RenderIcon();
    }

    internal void Quit() => ExitThread();

    // ---- Actualizaciones ----

    internal async Task CheckForUpdatesAsync(bool manual)
    {
        ReleaseInfo? update = null;
        string? error = null;
        try
        {
            update = await UpdateChecker.CheckAsync(UpdateChecker.CurrentVersion);
        }
        catch (Exception e)
        {
            error = e.Message;
        }
        OnUi(() =>
        {
            _settings.LastUpdateCheck = DateTime.Now;
            _settings.Save();
            if (error is not null)
            {
                _main?.RefreshUpdateState();
                if (manual) MessageBox.Show(L.T("Couldn't check for updates.\n\n{0}", error), "Cheddar", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (update is null || (!manual && update.Version.ToString() == _settings.SkippedVersion))
            {
                _availableUpdate = update is not null && update.Version.ToString() != _settings.SkippedVersion ? update : null;
                _main?.RefreshUpdateState();
                if (manual)
                    MessageBox.Show(L.T("You have the latest version (v{0}).", UpdateChecker.CurrentVersion), "Cheddar", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _availableUpdate = update;
            _main?.RefreshUpdateState();
            if (manual) ShowUpdateWindow(update);
            else if (_settings.NotifiedVersion != update.Version.ToString())
            {
                _settings.NotifiedVersion = update.Version.ToString();
                _settings.Save();
                _lastBalloonIsUpdate = true;
                ShowBalloon(10000, L.T("Update available"),
                    L.T("Cheddar v{0} is available. Click to see what's new.", update.Version), ToolTipIcon.Info);
            }
        });
    }

    internal void ShowUpdateWindow(ReleaseInfo update)
    {
        using var form = new UpdateForm(update);
        form.ShowDialog();
        if (form.Choice == UpdateForm.UpdateChoice.Skip)
        {
            _settings.SkippedVersion = update.Version.ToString();
            _settings.Save();
            _availableUpdate = null;
            _main?.RefreshUpdateState();
        }
    }

    protected override void ExitThreadCore()
    {
        _main?.CloseForExit();
        _main?.Dispose();
        _refreshTimer.Dispose();
        _updateTimer.Dispose();
        _deviceWindow.DestroyHandle();
        _tray.Visible = false;
        _tray.Dispose();
        _currentIcon?.Dispose();
        _ui.Dispose();
        base.ExitThreadCore();
    }
}

internal static class NativeMethods
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hwnd);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    public static extern bool AllowSetForegroundWindow(int processId);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    public static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    public static extern int RegisterWindowMessage(string name);
}

/// <summary>A second Cheddar.exe asks the running one to show its window (instead of a "already running" dialog).</summary>
internal static class SingleInstance
{
    private const int ASFW_ANY = -1;
    private static readonly IntPtr HWND_BROADCAST = new(0xFFFF);

    public static readonly int ShowMessage = NativeMethods.RegisterWindowMessage("io.github.wachitugo.cheddar.show-window");

    public static void SignalShow()
    {
        NativeMethods.AllowSetForegroundWindow(ASFW_ANY);
        NativeMethods.PostMessage(HWND_BROADCAST, ShowMessage, IntPtr.Zero, IntPtr.Zero);
    }
}

/// <summary>Ventana oculta que recibe <c>WM_DEVICECHANGE</c> (se conecta o desconecta un receptor) y avisa con retraso.</summary>
internal sealed class DeviceChangeWindow : NativeWindow
{
    private const int WM_DEVICECHANGE = 0x0219;
    private readonly System.Windows.Forms.Timer _debounce = new() { Interval = 1500 };

    private readonly Action _onShowRequest;

    /// <param name="onShowRequest">Another instance asked to show the main window (<see cref="SingleInstance"/>).</param>
    public DeviceChangeWindow(Action onChange, Action onShowRequest)
    {
        _onShowRequest = onShowRequest;
        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            onChange();
        };
        CreateHandle(new CreateParams { Caption = "CheddarDeviceWatcher" });
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == SingleInstance.ShowMessage && SingleInstance.ShowMessage != 0)
        {
            _onShowRequest();
            return;
        }
        if (m.Msg == WM_DEVICECHANGE)
        {
            _debounce.Stop();
            _debounce.Start();
        }
        base.WndProc(ref m);
    }
}
