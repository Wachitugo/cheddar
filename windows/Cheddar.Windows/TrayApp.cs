using System.Diagnostics;
using Cheddar.Core;
using Cheddar.Core.Updates;
using Cheddar.Windows.UI;

namespace Cheddar.Windows;

/// <summary>App de bandeja: ícono con la batería, menú con los mouses, avisos y actualizaciones.</summary>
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

    private PreferencesForm? _preferences;
    private MeasureDpiForm? _dpiForm;
    private MeasurePollingForm? _pollingForm;

    public TrayApp()
    {
        _ui.CreateControl();
        _devices = new DeviceManager(_settings.IncludeExperimental);
        _devices.Changed += () => OnUi(RenderAll);
        _devices.ReadingReceived += (mouse, reading) => OnUi(() => CheckLowBattery(mouse, reading));

        _tray = new NotifyIcon { Text = "Cheddar", ContextMenuStrip = _menu, Visible = true };
        _tray.MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) ShowMenuAtCursor();
        };
        _tray.BalloonTipClicked += (_, _) => { if (_lastBalloonIsUpdate && _availableUpdate is not null) ShowUpdateWindow(_availableUpdate); };
        _menu.Opening += (_, _) => BuildMenu();
        BuildMenu();
        RenderIcon();

        _refreshTimer.Tick += (_, _) => RefreshInBackground(redetect: false);
        ApplyRefreshInterval();

        _deviceWindow = new DeviceChangeWindow(() => RefreshInBackground(redetect: true));

        _updateTimer.Interval = 10_000; // primer chequeo a los 10 s
        _updateTimer.Tick += (_, _) =>
        {
            _updateTimer.Interval = (int)TimeSpan.FromHours(24).TotalMilliseconds;
            if (_settings.CheckForUpdates) _ = CheckForUpdatesAsync(manual: false);
        };
        _updateTimer.Start();

        RefreshInBackground(redetect: true);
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
            finally
            {
                Interlocked.Exchange(ref _busy, 0);
            }
        });
    }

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
        _tray.ShowBalloonTip(8000, "Batería baja", $"{mouse.Name}: queda {reading.Percent} %. Conéctalo para cargarlo.", ToolTipIcon.Warning);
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
        _preferences?.RefreshDevices(_devices);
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
        if (mice.Count == 0) return "Cheddar · no se encontró ningún mouse compatible";
        var lines = mice.Select(m =>
        {
            var s = _devices.State(m.Id);
            var pct = s?.Percent is { } p ? $"{p} %" : "--";
            var charging = s?.Charging == true ? " ⚡" : "";
            return $"{m.Name}: {pct}{charging}";
        });
        return "Cheddar\n" + string.Join("\n", lines);
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

    private void ShowMenuAtCursor()
    {
        // NotifyIcon solo abre el menú con clic derecho; este truco lo abre también con el izquierdo.
        var method = typeof(NotifyIcon).GetMethod("ShowContextMenu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        method?.Invoke(_tray, null);
    }

    private void BuildMenu()
    {
        _menu.Items.Clear();
        if (_availableUpdate is { } update)
        {
            var item = new ToolStripMenuItem($"🎉 Actualización disponible: v{update.Version}") { Font = new Font(_menu.Font, FontStyle.Bold) };
            item.Click += (_, _) => ShowUpdateWindow(update);
            _menu.Items.Add(item);
            _menu.Items.Add(new ToolStripSeparator());
        }

        var mice = _devices.Mice;
        if (mice.Count == 0)
        {
            _menu.Items.Add(new ToolStripMenuItem("No se encontró ningún mouse compatible") { Enabled = false });
            var help = new ToolStripMenuItem("¿Tu mouse no aparece? Repórtalo…");
            help.Click += (_, _) => Open($"{RepositoryUrl}/issues/new?template=windows_beta.yml");
            _menu.Items.Add(help);
        }
        var primaryId = _devices.PrimaryMouse(_settings.PrimaryMouseId)?.Id;
        foreach (var mouse in mice)
        {
            var state = _devices.State(mouse.Id);
            var pct = state?.Percent is { } p ? $"{p} %" : "--";
            var extra = new List<string>();
            if (state?.Charging == true) extra.Add("cargando ⚡");
            if (state?.Stale == true) extra.Add("en reposo");
            if (mouse.Status == DriverStatus.Experimental) extra.Add("Experimental");
            var suffix = extra.Count > 0 ? $"   ({string.Join(" · ", extra)})" : "";
            var item = new ToolStripMenuItem($"{state?.ModelName ?? mouse.Name}  —  {pct}{suffix}")
            {
                Checked = mouse.Id == primaryId && mice.Count > 1,
                ToolTipText = $"{mouse.Brand} · {mouse.Identifier} · driver {mouse.DriverId}"
                    + (state?.Updated is { } u ? $"\nÚltima lectura: {u:HH:mm}" : ""),
            };
            item.Click += (_, _) =>
            {
                _settings.PrimaryMouseId = mouse.Id;
                _settings.Save();
                RenderIcon();
            };
            _menu.Items.Add(item);
        }

        _menu.Items.Add(new ToolStripSeparator());
        Add("Actualizar ahora", () => RefreshInBackground(redetect: true));
        Add("Medir DPI…", ShowDpiWindow);
        Add("Medir polling rate…", ShowPollingWindow);
        _menu.Items.Add(new ToolStripSeparator());
        Add("Preferencias…", ShowPreferences);
        Add("Buscar actualizaciones…", () => _ = CheckForUpdatesAsync(manual: true));
        Add("Acerca de Cheddar (beta)", () => Open(RepositoryUrl));
        _menu.Items.Add(new ToolStripSeparator());
        Add("Salir", ExitThread);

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

    private static void Show<T>(ref T? form, Func<T> create) where T : Form
    {
        if (form is null || form.IsDisposed) form = create();
        form.Show();
        if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
        form.Activate();
    }

    private void ShowDpiWindow() => Show(ref _dpiForm, () => new MeasureDpiForm());
    private void ShowPollingWindow() => Show(ref _pollingForm, () => new MeasurePollingForm());

    private void ShowPreferences() => Show(ref _preferences, () =>
    {
        var form = new PreferencesForm(_settings, _devices, () => _ = CheckForUpdatesAsync(manual: true));
        form.SettingsChanged += OnSettingsChanged;
        return form;
    });

    private void OnSettingsChanged()
    {
        _settings.Save();
        ApplyRefreshInterval();
        if (_devices.IncludeExperimental != _settings.IncludeExperimental)
        {
            _devices.IncludeExperimental = _settings.IncludeExperimental;
            RefreshInBackground(redetect: true);
        }
        RenderIcon();
    }

    // ---- Actualizaciones ----

    private async Task CheckForUpdatesAsync(bool manual)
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
            _preferences?.RefreshUpdateStatus();
            if (error is not null)
            {
                if (manual) MessageBox.Show($"No se pudo comprobar si hay actualizaciones.\n\n{error}", "Cheddar", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (update is null || (!manual && update.Version.ToString() == _settings.SkippedVersion))
            {
                _availableUpdate = update is not null && update.Version.ToString() != _settings.SkippedVersion ? update : null;
                if (manual)
                    MessageBox.Show($"Tienes la versión más reciente (v{UpdateChecker.CurrentVersion}).", "Cheddar", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _availableUpdate = update;
            if (manual) ShowUpdateWindow(update);
            else if (_settings.NotifiedVersion != update.Version.ToString())
            {
                _settings.NotifiedVersion = update.Version.ToString();
                _settings.Save();
                _lastBalloonIsUpdate = true;
                _tray.ShowBalloonTip(10000, "Actualización disponible",
                    $"Cheddar v{update.Version} ya está disponible. Haz clic para ver las novedades.", ToolTipIcon.Info);
            }
        });
    }

    private void ShowUpdateWindow(ReleaseInfo update)
    {
        using var form = new UpdateForm(update);
        var result = form.ShowDialog();
        if (form.Choice == UpdateForm.UpdateChoice.Skip)
        {
            _settings.SkippedVersion = update.Version.ToString();
            _settings.Save();
            _availableUpdate = null;
        }
        _ = result;
    }

    protected override void ExitThreadCore()
    {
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

/// <summary>Ventana oculta que recibe <c>WM_DEVICECHANGE</c> (se conecta o desconecta un receptor) y avisa con retraso.</summary>
internal sealed class DeviceChangeWindow : NativeWindow
{
    private const int WM_DEVICECHANGE = 0x0219;
    private readonly System.Windows.Forms.Timer _debounce = new() { Interval = 1500 };

    public DeviceChangeWindow(Action onChange)
    {
        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            onChange();
        };
        CreateHandle(new CreateParams { Caption = "CheddarDeviceWatcher" });
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_DEVICECHANGE)
        {
            _debounce.Stop();
            _debounce.Start();
        }
        base.WndProc(ref m);
    }
}
