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
        FormKit.Setup(this, L.T("Cheddar Preferences"), Width_ + 40);
        var column = FormKit.Column(Width_);

        column.Controls.Add(FormKit.Title(L.T("Preferences")));
        column.Controls.Add(FormKit.Text(L.T("Cheddar for Windows v{0} (beta)", UpdateChecker.CurrentVersion), Width_, muted: true));

        // General
        column.Controls.Add(FormKit.Section(L.T("General")));
        var interval = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
        foreach (var seconds in AppSettings.RefreshOptions) interval.Items.Add(seconds < 60 ? $"{seconds} s" : $"{seconds / 60} min");
        interval.SelectedIndex = Math.Max(0, Array.IndexOf(AppSettings.RefreshOptions, settings.RefreshSeconds));
        interval.SelectedIndexChanged += (_, _) => Change(() => settings.RefreshSeconds = AppSettings.RefreshOptions[interval.SelectedIndex]);
        column.Controls.Add(FormKit.Row(FormKit.Inline(L.T("Read the battery every")), interval));

        var showPercent = Check(L.T("Show the percentage in the icon (instead of the filling mouse)"), settings.ShowPercentInIcon,
            v => settings.ShowPercentInIcon = v);
        column.Controls.Add(showPercent);

        var startup = new CheckBox { Text = L.T("Open Cheddar when Windows starts"), AutoSize = true, Checked = StartupRegistration.IsEnabled };
        startup.CheckedChanged += (_, _) =>
        {
            try { StartupRegistration.Set(startup.Checked); }
            catch (Exception e) { MessageBox.Show(e.Message, "Cheddar", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        };
        column.Controls.Add(startup);

        var language = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        foreach (var (code, _) in L.Languages) language.Items.Add(L.LanguageName(code));
        var launchLanguage = settings.Language;
        language.SelectedIndex = Math.Max(0, Array.FindIndex(L.Languages, l => l.Code == settings.Language));
        var restart = FormKit.Button(L.T("Restart Cheddar"), (_, _) => Program.Restart());
        var restartHint = new Label { AutoSize = true, ForeColor = SystemColors.GrayText, Text = L.T("Restart Cheddar to apply the new language."), Margin = new Padding(0, 2, 0, 2) };
        restart.Visible = restartHint.Visible = false;
        language.SelectedIndexChanged += (_, _) => Change(() =>
        {
            settings.Language = L.Languages[language.SelectedIndex].Code;
            restart.Visible = restartHint.Visible = settings.Language != launchLanguage;
        });
        column.Controls.Add(FormKit.Row(FormKit.Inline(L.T("Language:")), language, restart));
        column.Controls.Add(restartHint);

        // Batería baja
        column.Controls.Add(FormKit.Section(L.T("Low battery")));
        var threshold = new NumericUpDown { Minimum = 5, Maximum = 50, Increment = 5, Width = 70, Value = Math.Clamp(settings.LowBatteryThreshold, 5, 50) };
        threshold.ValueChanged += (_, _) => Change(() => settings.LowBatteryThreshold = (int)threshold.Value);
        column.Controls.Add(FormKit.Row(FormKit.Inline(L.T("Warn and turn the icon red at")), threshold, FormKit.Inline(L.T("% or less"))));
        column.Controls.Add(Check(L.T("Show a Windows notification"), settings.LowBatteryNotification, v => settings.LowBatteryNotification = v));

        // Dispositivos
        column.Controls.Add(FormKit.Section(L.T("Devices")));
        _devicesList.Columns.Add(L.T("Mouse"), 170);
        _devicesList.Columns.Add(L.T("Brand"), 80);
        _devicesList.Columns.Add("ID", 90);
        _devicesList.Columns.Add(L.T("Status"), 100);
        column.Controls.Add(_devicesList);
        _primary.SelectedIndexChanged += (_, _) =>
        {
            if (_primary.SelectedItem is DeviceItem item) Change(() => settings.PrimaryMouseId = item.Id);
        };
        column.Controls.Add(FormKit.Row(FormKit.Inline(L.T("Show in the icon:")), _primary));
        column.Controls.Add(Check(L.T("Use experimental drivers (not tested on hardware)"), settings.IncludeExperimental,
            v => settings.IncludeExperimental = v));
        column.Controls.Add(FormKit.Text(L.T("Drivers only read the battery: they never change the mouse's settings."), Width_, muted: true));

        // Actualizaciones
        column.Controls.Add(FormKit.Section(L.T("Updates")));
        column.Controls.Add(Check(L.T("Check for updates automatically (once a day)"), settings.CheckForUpdates,
            v => settings.CheckForUpdates = v));
        column.Controls.Add(FormKit.Row(FormKit.Button(L.T("Check now"), (_, _) => checkNow()), _updateStatus));

        column.Controls.Add(FormKit.Row(
            FormKit.Button(L.T("GitHub repository"), (_, _) => TrayApp.Open(TrayApp.RepositoryUrl)),
            FormKit.Button(L.T("Support the project ☕"), (_, _) => TrayApp.Open("https://ko-fi.com/wachitugo")),
            FormKit.Button(L.T("Close"), (_, _) => Close())));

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
            _devicesList.Items.Add(new ListViewItem([mouse.Name, mouse.Brand, mouse.Identifier, L.T(mouse.Status.Title()) + pct]));
        }
        if (devices.Mice.Count == 0) _devicesList.Items.Add(new ListViewItem([L.T("(no supported mouse)"), "", "", ""]));
        _devicesList.EndUpdate();

        _primary.Items.Clear();
        _primary.Items.Add(new DeviceItem("", L.T("Automatic (lowest battery)")));
        foreach (var mouse in devices.Mice) _primary.Items.Add(new DeviceItem(mouse.Id, mouse.Name));
        _primary.SelectedItem = _primary.Items.Cast<DeviceItem>().FirstOrDefault(i => i.Id == _settings.PrimaryMouseId) ?? _primary.Items[0];
        _loading = wasLoading;
    }

    public void RefreshUpdateStatus()
    {
        if (IsDisposed) return;
        _updateStatus.Text = _settings.LastUpdateCheck is { } t ? L.T("Last checked: {0}", t.ToString("g", System.Globalization.CultureInfo.CurrentCulture)) : L.T("Not checked yet");
    }

    private sealed record DeviceItem(string Id, string Name)
    {
        public override string ToString() => Name;
    }
}
