using Cheddar.Core;
using Cheddar.Core.Updates;

namespace Cheddar.Windows.UI;

/// <summary>Preferencias: actualización, ícono, batería baja, inicio con Windows, dispositivos y actualizaciones.</summary>
internal sealed class PreferencesForm : Form
{
    private const int Width_ = 460;
    private readonly AppSettings _settings;
    private readonly ListView _devicesList = new()
    {
        View = View.Details,
        FullRowSelect = true,
        HeaderStyle = ColumnHeaderStyle.Nonclickable,
        Height = 130,
        Width = Width_,
        Margin = new Padding(0, 4, 0, 4),
    };
    private readonly ComboBox _primary = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
    private readonly Label _updateStatus = new() { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(0, 6, 0, 0) };
    private bool _loading;

    public event Action? SettingsChanged;

    public PreferencesForm(AppSettings settings, DeviceManager devices, Action checkNow)
    {
        _settings = settings;
        _loading = true;
        FormKit.Setup(this, "Preferencias de Cheddar", Width_ + 40);
        var column = FormKit.Column(Width_);

        column.Controls.Add(FormKit.Title("Preferencias"));
        column.Controls.Add(FormKit.Text($"Cheddar para Windows v{UpdateChecker.CurrentVersion} (beta)", Width_, muted: true));

        // General
        column.Controls.Add(FormKit.Section("General"));
        var interval = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
        foreach (var seconds in AppSettings.RefreshOptions) interval.Items.Add(seconds < 60 ? $"{seconds} s" : $"{seconds / 60} min");
        interval.SelectedIndex = Math.Max(0, Array.IndexOf(AppSettings.RefreshOptions, settings.RefreshSeconds));
        interval.SelectedIndexChanged += (_, _) => Change(() => settings.RefreshSeconds = AppSettings.RefreshOptions[interval.SelectedIndex]);
        column.Controls.Add(FormKit.Row(FormKit.Inline("Leer la batería cada"), interval));

        var showPercent = Check("Mostrar el porcentaje en el ícono (en vez del mouse que se llena)", settings.ShowPercentInIcon,
            v => settings.ShowPercentInIcon = v);
        column.Controls.Add(showPercent);

        var startup = new CheckBox { Text = "Abrir Cheddar al iniciar Windows", AutoSize = true, Checked = StartupRegistration.IsEnabled };
        startup.CheckedChanged += (_, _) =>
        {
            try { StartupRegistration.Set(startup.Checked); }
            catch (Exception e) { MessageBox.Show(e.Message, "Cheddar", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        };
        column.Controls.Add(startup);

        // Batería baja
        column.Controls.Add(FormKit.Section("Batería baja"));
        var threshold = new NumericUpDown { Minimum = 5, Maximum = 50, Increment = 5, Width = 70, Value = Math.Clamp(settings.LowBatteryThreshold, 5, 50) };
        threshold.ValueChanged += (_, _) => Change(() => settings.LowBatteryThreshold = (int)threshold.Value);
        column.Controls.Add(FormKit.Row(FormKit.Inline("Avisar y poner el ícono en rojo con"), threshold, FormKit.Inline("% o menos")));
        column.Controls.Add(Check("Mostrar una notificación de Windows", settings.LowBatteryNotification, v => settings.LowBatteryNotification = v));

        // Dispositivos
        column.Controls.Add(FormKit.Section("Dispositivos"));
        _devicesList.Columns.Add("Mouse", 170);
        _devicesList.Columns.Add("Marca", 80);
        _devicesList.Columns.Add("ID", 90);
        _devicesList.Columns.Add("Estado", 100);
        column.Controls.Add(_devicesList);
        _primary.SelectedIndexChanged += (_, _) =>
        {
            if (_primary.SelectedItem is DeviceItem item) Change(() => settings.PrimaryMouseId = item.Id);
        };
        column.Controls.Add(FormKit.Row(FormKit.Inline("Mostrar en el ícono:"), _primary));
        column.Controls.Add(Check("Usar drivers experimentales (sin probar en hardware)", settings.IncludeExperimental,
            v => settings.IncludeExperimental = v));
        column.Controls.Add(FormKit.Text("Los drivers solo leen la batería: nunca cambian la configuración del mouse.", Width_, muted: true));

        // Actualizaciones
        column.Controls.Add(FormKit.Section("Actualizaciones"));
        column.Controls.Add(Check("Buscar actualizaciones automáticamente (una vez al día)", settings.CheckForUpdates,
            v => settings.CheckForUpdates = v));
        column.Controls.Add(FormKit.Row(FormKit.Button("Buscar ahora", (_, _) => checkNow()), _updateStatus));

        column.Controls.Add(FormKit.Row(
            FormKit.Button("Repositorio en GitHub", (_, _) => TrayApp.Open(TrayApp.RepositoryUrl)),
            FormKit.Button("Apoyar el proyecto ☕", (_, _) => TrayApp.Open("https://ko-fi.com/wachitugo")),
            FormKit.Button("Cerrar", (_, _) => Close())));

        Controls.Add(column);
        RefreshDevices(devices);
        RefreshUpdateStatus();
        _loading = false;
    }

    private CheckBox Check(string text, bool value, Action<bool> set)
    {
        var box = new CheckBox { Text = text, AutoSize = true, Checked = value, Margin = new Padding(0, 4, 0, 2) };
        box.CheckedChanged += (_, _) => Change(() => set(box.Checked));
        return box;
    }

    private void Change(Action apply)
    {
        if (_loading) return;
        apply();
        SettingsChanged?.Invoke();
    }

    public void RefreshDevices(DeviceManager devices)
    {
        if (IsDisposed) return;
        var wasLoading = _loading;
        _loading = true;
        _devicesList.BeginUpdate();
        _devicesList.Items.Clear();
        foreach (var mouse in devices.Mice)
        {
            var state = devices.State(mouse.Id);
            var pct = state?.Percent is { } p ? $" · {p} %" : "";
            _devicesList.Items.Add(new ListViewItem([mouse.Name, mouse.Brand, mouse.Identifier, mouse.Status.Title() + pct]));
        }
        if (devices.Mice.Count == 0) _devicesList.Items.Add(new ListViewItem(["(ningún mouse compatible)", "", "", ""]));
        _devicesList.EndUpdate();

        _primary.Items.Clear();
        _primary.Items.Add(new DeviceItem("", "Automático (el de menor batería)"));
        foreach (var mouse in devices.Mice) _primary.Items.Add(new DeviceItem(mouse.Id, mouse.Name));
        _primary.SelectedItem = _primary.Items.Cast<DeviceItem>().FirstOrDefault(i => i.Id == _settings.PrimaryMouseId) ?? _primary.Items[0];
        _loading = wasLoading;
    }

    public void RefreshUpdateStatus()
    {
        if (IsDisposed) return;
        _updateStatus.Text = _settings.LastUpdateCheck is { } t ? $"Última comprobación: {t:dd-MM-yyyy HH:mm}" : "Aún no se ha comprobado";
    }

    private sealed record DeviceItem(string Id, string Name)
    {
        public override string ToString() => Name;
    }
}
