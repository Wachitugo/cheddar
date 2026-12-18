using Cheddar.Core;
using Cheddar.Core.Updates;
using Cheddar.Windows.Taskbar;

namespace Cheddar.Windows.UI;

/// <summary>
/// Cheddar's main window: a sidebar with Devices, Widget, Tools, Device configuration, Preferences and About.
/// Closing it keeps Cheddar in the tray (or exits, per Preferences). Uses Cheddar's own palettes, not the Windows light/dark mode.
/// </summary>
internal sealed partial class MainForm : Form
{
    public enum Section { Devices, Widget, Tools, Configuration, Preferences, About }

    public const string IssueNewMouseUrl = TrayApp.RepositoryUrl + "/issues/new?template=new_device.yml";
    public const string IssuesUrl = TrayApp.RepositoryUrl + "/issues";
    public const string CaptureProtocolUrl = TrayApp.RepositoryUrl + "/blob/main/CONTRIBUTING.md#capture-a-protocol";
    public const string LicenseUrl = TrayApp.RepositoryUrl + "/blob/main/LICENSE";
    public const string KofiUrl = "https://ko-fi.com/wachitugo";

    private readonly TrayApp _app;
    private Theme _theme = Theme.Current();
    private readonly Panel _sidebar = new() { Dock = DockStyle.Left };
    private readonly ScrollView _content = new() { Dock = DockStyle.Fill };
    private Stack? _widgetPage;
    private readonly Icon? _appIcon;
    private Icon? _levelIcon;
    private (int Percent, bool Low, bool Dim)? _level;
    /// <summary>Above the scrolling part: the title and preview of the Widget section.</summary>
    private readonly Stack _pinned = new() { Dock = DockStyle.Top, Visible = false, Gap = 14 };
    private NavHighlight _highlight = new();
    private readonly Dictionary<Section, NavButton> _nav = [];
    private readonly Dictionary<string, DeviceCard> _cards = [];
    private Stack? _page;
    private Section _section = Section.Devices;
    private SettingRow? _updateRow;
    private bool _allowClose;
    private bool _boundsReady;

    public MainForm(TrayApp app)
    {
        _app = app;
        Text = "Cheddar";
        AutoScaleMode = AutoScaleMode.None;
        Font = Theme.Ui(9.5f);
        KeyPreview = true;
        try
        {
            using var stream = typeof(MainForm).Assembly.GetManifestResourceStream("Cheddar.ico");
            if (stream is not null) Icon = _appIcon = new Icon(stream);
        }
        catch
        {
            // No embedded icon: the default one is used.
        }
        MinimumSize = new Size(this.S(800), this.S(560));
        RestoreBounds_();
        Controls.Add(_content);
        Controls.Add(_pinned);
        Controls.Add(_sidebar);
        _content.Resize += (_, _) => FitPage();
        // Screenshots in CI: CHEDDAR_DEMO_SECTION=Preferences opens that section.
        if (Demo && Enum.TryParse<Section>(Environment.GetEnvironmentVariable("CHEDDAR_DEMO_SECTION"), out var start)) _section = start;
        ApplyTheme();
        _boundsReady = true;
    }

    // ---- Window ----

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Dwm.Apply(Handle, _theme);
        WindowIdentity.Apply(Handle);
        Shell.AllowShellMessage(Handle, TaskbarButton.ButtonCreatedMessage);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        // Explorer created (or re-created) this window's taskbar button: show the battery on it.
        if (m.Msg == TaskbarButton.ButtonCreatedMessage && TaskbarButton.ButtonCreatedMessage != 0) _app.ApplyTaskbarButton();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        // Backup for TaskbarButtonCreated (it can arrive before the window is fully set up).
        BeginInvoke(_app.ApplyTaskbarButton);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        BeginInvoke(ApplyTheme);
    }

    /// <summary>The cheese of the window's icon (title bar, taskbar, Alt+Tab) is the battery; <c>null</c> = the plain icon.</summary>
    internal void ShowLevel((int Percent, bool Low, bool Dim)? level)
    {
        if (level == _level) return;
        _level = level;
        var old = _levelIcon;
        _levelIcon = level is { } l ? CheddarArt.LevelIcon(l.Percent, l.Low, l.Dim) : null;
        Icon = _levelIcon ?? _appIcon;
        old?.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        DropWidgetPage();
        _levelIcon?.Dispose();
        _appIcon?.Dispose();
    }

    /// <summary>Rebuilds the whole window with the current palette (palette or DPI change).</summary>
    private void ApplyTheme() => Dissolve.Play(this, ClientRectangle, 320, 0, Rebuild);

    private void Rebuild()
    {
        if (IsDisposed) return;
        _theme = Theme.Current();
        DropWidgetPage();
        BackColor = _theme.Background;
        _content.BackColor = _theme.Background;
        _content.SetTheme(_theme);
        if (IsHandleCreated) Dwm.Apply(Handle, _theme);
        BuildSidebar();
        ShowSection(_section);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SaveBounds();
        if (!_allowClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            if (_app.Settings.CloseToTaskbar) WindowState = FormWindowState.Minimized;
            else if (_app.Settings.CloseToTray) _app.HideMainWindow();
            else _app.Quit();
            return;
        }
        base.OnFormClosing(e);
    }

    /// <summary>Closes the window for real (Cheddar is exiting).</summary>
    public void CloseForExit()
    {
        _allowClose = true;
        Close();
    }

    protected override void OnResizeEnd(EventArgs e)
    {
        base.OnResizeEnd(e);
        SaveBounds();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (WindowState == FormWindowState.Maximized) SaveBounds();
    }

    private void SaveBounds()
    {
        if (!_boundsReady || WindowState == FormWindowState.Minimized) return;
        var b = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        _app.Settings.WindowBounds = $"{b.X},{b.Y},{b.Width},{b.Height}";
        _app.Settings.WindowMaximized = WindowState == FormWindowState.Maximized;
        _app.Settings.Save();
    }

    private void RestoreBounds_()
    {
        var parts = _app.Settings.WindowBounds.Split(',');
        if (parts.Length == 4 && parts.All(p => int.TryParse(p, out _)))
        {
            var r = new Rectangle(int.Parse(parts[0]), int.Parse(parts[1]), int.Parse(parts[2]), int.Parse(parts[3]));
            var visible = Screen.AllScreens.Any(s =>
            {
                var overlap = Rectangle.Intersect(s.WorkingArea, r);
                return overlap.Width >= this.S(200) && overlap.Height >= this.S(120);
            });
            if (visible && r.Width >= MinimumSize.Width && r.Height >= MinimumSize.Height)
            {
                StartPosition = FormStartPosition.Manual;
                Bounds = r;
                if (_app.Settings.WindowMaximized) WindowState = FormWindowState.Maximized;
                return;
            }
        }
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(this.S(1000), this.S(680));
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.F5)
        {
            _app.RefreshNow();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ---- Sidebar ----

    private void BuildSidebar()
    {
        _sidebar.SuspendLayout();
        foreach (Control c in _sidebar.Controls.Cast<Control>().ToList()) c.Dispose();
        _sidebar.Controls.Clear();
        _nav.Clear();
        _highlight = new NavHighlight();
        _sidebar.Width = this.S(268);
        _sidebar.BackColor = _theme.Sidebar;

        var logo = new PictureBox
        {
            Image = CheddarArt.Render(this.S(36)),
            SizeMode = PictureBoxSizeMode.CenterImage,
            BackColor = _theme.Sidebar,
            Bounds = new Rectangle(this.S(18), this.S(20), this.S(36), this.S(36)),
        };
        var name = new Label
        {
            Text = "Cheddar",
            Font = Theme.Semibold(14f),
            ForeColor = _theme.Text,
            BackColor = _theme.Sidebar,
            AutoSize = true,
            Location = new Point(this.S(62), this.S(18)),
        };
        var beta = new Label
        {
            Text = L.T("for Windows · beta"),
            Font = Theme.Ui(8.5f),
            ForeColor = _theme.Muted,
            BackColor = _theme.Sidebar,
            AutoSize = true,
            Location = new Point(this.S(64), this.S(42)),
        };
        _sidebar.Controls.AddRange([logo, name, beta]);

        var y = this.S(84);
        foreach (var (section, glyph, text) in new[]
                 {
                     (Section.Devices, Theme.GlyphMouse, L.T("Devices")),
                     (Section.Widget, Theme.GlyphWidget, L.T("Widget")),
                     (Section.Tools, Theme.GlyphTools, L.T("Tools")),
                     (Section.Configuration, Theme.GlyphSliders, L.T("Mouse configuration")),
                     (Section.Preferences, Theme.GlyphSettings, L.T("Preferences")),
                     (Section.About, Theme.GlyphInfo, L.T("About")),
                 })
        {
            var button = new NavButton(_theme, glyph, text, _highlight)
            {
                Bounds = new Rectangle(this.S(8), y, this.S(252), this.S(42)),
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
            };
            button.Click += (_, _) => Navigate(section);
            _sidebar.Controls.Add(button);
            _nav[section] = button;
            y += this.S(42);
        }

        var version = new Label
        {
            Text = $"v{UpdateChecker.CurrentVersion}",
            Font = Theme.Ui(8.5f),
            ForeColor = _theme.Muted,
            BackColor = _theme.Sidebar,
            AutoSize = true,
            Anchor = AnchorStyles.Left | AnchorStyles.Bottom,
            Location = new Point(this.S(20), _sidebar.Height - this.S(32)),
        };
        _sidebar.Controls.Add(version);
        _sidebar.ResumeLayout();
    }

    // ---- Pages ----

    public Section CurrentSection => _section;

    /// <summary>Opens a section the user chose: the old one dissolves into it.</summary>
    internal void Navigate(Section section, bool force = false)
    {
        if (section == _section && !force) return;
        _highlight.Select(_nav[section]);
        var area = ClientRectangle;
        area.X += _sidebar.Width;
        area.Width -= _sidebar.Width;
        Dissolve.Play(this, area, 240, this.S(14), () => ShowSection(section));
        foreach (var card in _cards.Values) card.Reveal(120);
    }

    public void ShowSection(Section section)
    {
        _section = section;
        _highlight.Select(_nav[section]);
        _content.SuspendLayout();
        // The Widget page is kept: it has dozens of controls, and building it again would delay every visit.
        if (_page is not null && _page == _widgetPage) _content.Take(_page);
        else _page?.Dispose();
        _cards.Clear();
        _updateRow = null;
        _pinned.Visible = section == Section.Widget;
        if (section == Section.Widget && _widgetPage is not null)
        {
            _page = _widgetPage;
            _content.ResumeLayout();
            FitPage();
            _content.Show(_page);
            _preview?.Invalidate();
            return;
        }
        _page = new Stack { BackColor = _theme.Background, Gap = 14, Location = Point.Empty };
        _page.SuspendLayout();
        switch (section)
        {
            case Section.Devices: BuildDevices(_page); break;
            case Section.Widget:
                BuildPinned();
                BuildWidget(_page);
                _widgetPage = _page;
                break;
            case Section.Tools: BuildTools(_page); break;
            case Section.Configuration: BuildConfiguration(_page); break;
            case Section.Preferences: BuildPreferences(_page); break;
            case Section.About: BuildAbout(_page); break;
        }
        _page.ResumeLayout(false);
        _content.ResumeLayout();
        FitPage();
        _content.Show(_page);
    }

    private void FitPage()
    {
        if (_page is null) return;
        var width = _content.Width;
        var side = this.S(36);
        var right = Math.Max(side, width - side - this.S(860));
        _page.Padding = new Padding(side, this.S(_pinned.Visible ? 8 : 28), right, this.S(36));
        _pinned.Padding = new Padding(side, this.S(28), right, this.S(12));
        if (_pinned.Visible) _pinned.PerformLayout();
        _page.Width = width;
        _page.PerformLayout();
    }

    private SettingRow Header(string title, string? subtitle, Control? control = null) => new(_theme, title, subtitle, control, header: true);

    private Card NewCard(params Control[] children)
    {
        var card = new Card(_theme);
        card.Controls.AddRange(children);
        return card;
    }

    private TextBlock Muted(string text) => new(text, Theme.Ui(9f), _theme.Muted, _theme.Card);

    private TextBlock SectionTitle(string text) =>
        new(text, Theme.Semibold(11f), _theme.Text, _theme.Background) { Margin = Padding.Empty };

    /// <param name="back">Color behind the button (the card's by default).</param>
    private CheddarButton MakeButton(string text, Action onClick, bool primary = false, Color? back = null)
    {
        var button = new CheddarButton(_theme, text, primary, back ?? _theme.Card);
        button.Click += (_, _) => onClick();
        return button;
    }

    private LinkLabel MakeLink(string text, string url, Color back)
    {
        var link = new LinkLabel
        {
            Text = text,
            AutoSize = true,
            BackColor = back,
            LinkColor = _theme.Link,
            ActiveLinkColor = _theme.Link,
            VisitedLinkColor = _theme.Link,
            LinkBehavior = LinkBehavior.HoverUnderline,
            Font = Theme.Ui(9.5f),
            UseMnemonic = false,
        };
        link.LinkClicked += (_, _) => TrayApp.Open(url);
        return link;
    }

    private Dropdown MakeCombo(IEnumerable<string> items, int selected, int width, Action<int> onChange) =>
        new(_theme, items, selected, width, onChange);

    private ToggleSwitch MakeToggle(bool value, Action<bool> onChange)
    {
        var toggle = new ToggleSwitch(_theme, value);
        toggle.CheckedChanged += (_, _) => onChange(toggle.Checked);
        return toggle;
    }

    // ---- Devices ----

    /// <summary>Set by CHEDDAR_DEMO=1 (README screenshots in CI): sample mice instead of the real ones.</summary>
    private static readonly bool Demo = Environment.GetEnvironmentVariable("CHEDDAR_DEMO") == "1";

    private IReadOnlyList<DeviceView> CurrentDevices()
    {
        if (Demo)
        {
            var now = DateTime.Now;
            return
            [
                new("demo-1", "Attack Shark X11", "Attack Shark", "1D57:FA60", DriverStatus.Experimental, 82, false, false, now),
                new("demo-2", "Logitech G Pro X Superlight", "Logitech", "046D:C547", DriverStatus.Experimental, 41, true, false, now),
                new("demo-3", "Razer Viper Ultimate", "Razer", "1532:007B", DriverStatus.Experimental, 12, false, false, now.AddMinutes(-3)),
            ];
        }
        var devices = _app.Devices;
        return devices.Mice.Select(m =>
        {
            var s = devices.State(m.Id);
            return new DeviceView(m.Id, m.DisplayName(s), m.Brand, m.Identifier, m.EffectiveStatus(s), s?.Percent, s?.Charging, s?.Stale == true, s?.Updated,
                m.Kind, m.HelpUrl);
        }).ToList();
    }

    private void BuildDevices(Stack page)
    {
        page.Controls.Add(Header(L.T("Devices"), L.T("Battery of your mice and keyboards. Cheddar reads it every {0}.", IntervalText(_app.Settings.RefreshSeconds)),
            MakeButton(L.T("Refresh now"), _app.RefreshNow, back: _theme.Background)));

        if (_app.AvailableUpdate is { } update)
        {
            page.Controls.Add(NewCard(new SettingRow(_theme, L.T("🎉 Update available: v{0}", update.Version),
                L.T("You have v{0}.", UpdateChecker.CurrentVersion),
                MakeButton(L.T("See what's new"), () => _app.ShowUpdateWindow(update), primary: true))));
        }

        if (_app.PinGuideVisible || Environment.GetEnvironmentVariable("CHEDDAR_DEMO_PIN_GUIDE") == "1")
        {
            page.Controls.Add(NewCard(
                new SettingRow(_theme, L.T("Cheddar's icon is hidden behind the ^ arrow"),
                    L.T("Pin it to the taskbar to see the battery at a glance: turn Cheddar on in the taskbar settings, or drag the icon from the ^ menu onto the taskbar."), null),
                new WrapRow(_theme.Card,
                    MakeButton(L.T("Open taskbar settings"), Shell.OpenTaskbarSettings, primary: true),
                    MakeButton(L.T("Don't show again"), _app.DismissPinGuide))));
        }

        var mice = CurrentDevices();
        if (mice.Count == 0)
        {
            var empty = NewCard(
                new TextBlock(L.T("No supported device found"), Theme.Semibold(12f), _theme.Text, _theme.Card),
                Muted(L.T("Connect your mouse or keyboard (or its receiver) and press Refresh. Cheddar only lists devices whose battery it knows how to read, and it only reads: it never changes them.")),
                MakeLink(L.T("Your mouse doesn't appear? Tell us which one it is"), IssueNewMouseUrl, _theme.Card));
            empty.Padding = new Padding(this.S(24), this.S(22), this.S(24), this.S(22));
            page.Controls.Add(empty);
            return;
        }
        var groups = mice.GroupBy(m => m.Kind).OrderBy(g => g.Key).ToList();
        foreach (var group in groups)
        {
            if (groups.Count > 1)
                page.Controls.Add(SectionTitle(group.Key switch
                {
                    DeviceKind.Keyboard => L.T("Keyboards"),
                    DeviceKind.Other => L.T("Other devices"),
                    _ => L.T("Mice"),
                }));
            var grid = new CardGrid { BackColor = _theme.Background };
            page.Controls.Add(grid);
            foreach (var view in group)
            {
                var id = view.Id;
                var card = new DeviceCard(_theme, view, () => _app.Settings.ThresholdFor(id));
                _cards[view.Id] = card;
                grid.Controls.Add(card);
                if (view.HelpUrl is { } help && view.Percent is null)
                    page.Controls.Add(MakeLink(L.T("Battery not supported yet: help us add it"), help, _theme.Background));
            }
        }
        var hint = new TextBlock(L.T("Experimental: the driver comes from third-party documentation and hasn't been verified on this hardware yet."),
            Theme.Ui(8.75f), _theme.Muted, _theme.Background);
        page.Controls.Add(hint);
        page.Controls.Add(MakeLink(L.T("Your mouse doesn't appear? Tell us which one it is"), IssueNewMouseUrl, _theme.Background));
    }

    /// <summary>New readings: updates the cards in place, or rebuilds the page if the list of mice changed.</summary>
    /// <param name="rebuild">Rebuild the Devices page (the pin guide banner appeared or was dismissed).</param>
    public void RefreshDevices(bool rebuild = false)
    {
        if (IsDisposed) return;
        if (_section == Section.Configuration) { RebuildKeepingScroll(_section); return; }
        if (_section == Section.Widget) { _preview?.Invalidate(); return; }
        if (_section != Section.Devices) return;
        if (rebuild) { ShowSection(Section.Devices); return; }
        var mice = CurrentDevices();
        if (mice.Count != _cards.Count || mice.Any(m => !_cards.ContainsKey(m.Id)))
        {
            ShowSection(Section.Devices);
            return;
        }
        foreach (var view in mice) _cards[view.Id].View = view;
    }

    public void RefreshUpdateState()
    {
        if (IsDisposed) return;
        if (_section == Section.Devices) ShowSection(Section.Devices);
        _updateRow?.SetDescription(LastCheckedText());
    }

    private static string IntervalText(int seconds) => seconds < 60 ? $"{seconds} s" : $"{seconds / 60} min";

    // ---- Tools ----

    private void BuildTools(Stack page)
    {
        page.Controls.Add(Header(L.T("Tools"), L.T("Measure what your mouse is really doing. They only measure: they don't change anything on the mouse.")));
        page.Controls.Add(NewCard(new SettingRow(_theme, L.T("Measure DPI"),
            L.T("Slide the mouse a known distance next to a ruler. Useful to check the real DPI of each level."),
            MakeButton(L.T("Open"), _app.ShowDpiWindow, primary: true))));
        page.Controls.Add(NewCard(new SettingRow(_theme, L.T("Measure polling rate"),
            L.T("Move the mouse in circles for 3 seconds to estimate how many reports per second it sends (125, 500, 1000 Hz…)."),
            MakeButton(L.T("Open"), _app.ShowPollingWindow, primary: true))));
    }

    // ---- Mouse configuration ----

    private void BuildConfiguration(Stack page)
    {
        var mice = CurrentDevices();
        var primaryId = _app.Devices.PrimaryMouse(_app.Settings.PrimaryMouseId)?.Id;
        var mouse = mice.FirstOrDefault(m => m.Id == primaryId) ?? mice.FirstOrDefault();
        page.Controls.Add(Header(L.T("Mouse configuration"),
            mouse is null ? L.T("Connect a supported mouse to see its settings.") : $"{mouse.Name} · {mouse.Brand} · {mouse.Identifier}"));

        // Aviso de batería baja: umbral general o propio de cada dispositivo.
        var devices = _app.Devices.Mice;
        if (devices.Count > 0)
        {
            var s = _app.Settings;
            var alerts = NewCard(new TextBlock(L.T("Low battery alert per device"), Theme.Semibold(11f), _theme.Text, _theme.Card));
            int[] levels = [5, 10, 15, 20, 25, 30, 35, 40, 45, 50];
            foreach (var device in devices)
            {
                var id = device.Id;
                var options = new List<string> { L.T("General ({0} %)", s.LowBatteryThreshold) };
                options.AddRange(levels.Select(l => $"{l} %"));
                var selected = s.LowBatteryThresholdOverrides.TryGetValue(id, out var own) ? Math.Max(0, Array.IndexOf(levels, own) + 1) : 0;
                var combo = MakeCombo(options, selected, 160, i => Change(() =>
                {
                    if (i == 0) s.LowBatteryThresholdOverrides.Remove(id);
                    else s.LowBatteryThresholdOverrides[id] = levels[i - 1];
                }));
                alerts.Controls.Add(new SettingRow(_theme, device.DisplayName(_app.Devices.State(id)),
                    $"{device.Brand} · {device.Identifier}", combo));
            }
            page.Controls.Add(alerts);
            page.Controls.Add(new TextBlock(L.T("Used for the low battery notice and the red and orange colors. Keyboards: Cheddar only reads their battery."),
                Theme.Ui(9f), _theme.Muted, _theme.Background));
        }

        var card = NewCard(new TextBlock(L.T("Mouse settings (hardware)"), Theme.Semibold(11f), _theme.Text, _theme.Card));
        foreach (var (title, measure) in new (string, Action?)[]
                 {
                     (L.T("DPI levels"), new Action(_app.ShowDpiWindow)),
                     (L.T("Polling rate"), new Action(_app.ShowPollingWindow)),
                     (L.T("Lift-off distance (LOD)"), null),
                     (L.T("Motion sync"), null),
                     (L.T("Angle snapping"), null),
                     (L.T("Ripple control"), null),
                     (L.T("Custom buttons"), null),
                     (L.T("Debounce"), null),
                     (L.T("Profiles"), null),
                     (L.T("RGB lighting"), null),
                     (L.T("Sleep timer"), null),
                 })
        {
            Control control = measure is not null
                ? MakeButton(L.T("Measure"), measure, back: _theme.Card)
                : MakeLink(L.T("Help enable it"), CaptureProtocolUrl, _theme.Card);
            card.Controls.Add(new SettingRow(_theme, title,
                L.T("Requires the manufacturer's protocol") + " · " + L.T("No protocol for this model"), control));
        }
        page.Controls.Add(card);
        page.Controls.Add(new TextBlock(
            L.T("These settings are stored in the mouse's memory and need the manufacturer's protocol. Cheddar never sends write commands that haven't been verified on real hardware, so your mouse can't be misconfigured."),
            Theme.Ui(9f), _theme.Muted, _theme.Background));
        page.Controls.Add(MakeLink(L.T("Help enable it"), CaptureProtocolUrl, _theme.Background));
    }

    // ---- Preferences ----

    private enum PreferencesTab { General, Colors, Icon, Alerts, Updates }

    private PreferencesTab _tab = PreferencesTab.General;

    private void BuildPreferences(Stack page)
    {
        page.Controls.Add(Header(L.T("Preferences"), L.T("Changes are saved automatically.")));
        var tabs = new WrapRow(_theme.Background) { Gap = 4 };
        foreach (var (tab, name) in new[]
                 {
                     (PreferencesTab.General, "General"), (PreferencesTab.Colors, "Colors"), (PreferencesTab.Icon, "Window and icon"),
                     (PreferencesTab.Alerts, "Low battery"), (PreferencesTab.Updates, "Updates"),
                 })
        {
            var button = new Choice(_theme, L.T(name), tab == _tab, _theme.Background, tab: true);
            button.CheckedChanged += (_, _) =>
            {
                if (!button.Checked) return;
                _tab = tab;
                var focus = button.Focused;
                BeginInvoke(() =>
                {
                    Navigate(Section.Preferences, force: true);
                    if (focus) _page?.Controls.OfType<WrapRow>().FirstOrDefault()?.Controls.OfType<Choice>().FirstOrDefault(c => c.Checked)?.Focus();
                });
            };
            tabs.Controls.Add(button);
        }
        page.Controls.Add(tabs);
        switch (_tab)
        {
            case PreferencesTab.General: BuildGeneral(page); break;
            case PreferencesTab.Colors: BuildColors(page); break;
            case PreferencesTab.Icon: BuildWindowAndIcon(page); break;
            case PreferencesTab.Alerts: BuildAlerts(page); break;
            case PreferencesTab.Updates: BuildUpdates(page); break;
        }
    }

    private void BuildColors(Stack page)
    {
        var s = _app.Settings;
        var palettes = new WrapRow(_theme.Card);
        foreach (var palette in Theme.Palettes)
        {
            var choice = new Choice(_theme, L.T(palette.Name), palette == _theme, _theme.Card, (g, r) =>
            {
                // A tiny window: sidebar, background and accent.
                Brushwork.Box(g, r, this.Sf(5), palette.Background, Color.FromArgb(120, _theme.Text));
                using var side = new SolidBrush(palette.Selected);
                g.FillRectangle(side, r.X + this.Sf(2), r.Y + this.Sf(3), r.Width * 0.26f, r.Height - this.Sf(6));
                using var accent = new SolidBrush(palette.Accent);
                g.FillEllipse(accent, r.Right - r.Height * 0.72f, r.Y + r.Height * 0.3f, r.Height * 0.42f, r.Height * 0.42f);
            }, new Size(32, 22));
            choice.CheckedChanged += (_, _) =>
            {
                if (!choice.Checked) return;
                Theme.Use(palette.Name);
                Change(() => s.Palette = palette.Name);
                BeginInvoke(ApplyTheme);
            };
            palettes.Controls.Add(choice);
        }
        page.Controls.Add(NewCard(
            new SettingRow(_theme, L.T("Color of Cheddar"), L.T("Soft tones that stay the same in the light and dark modes of Windows."), null),
            palettes));
        page.Controls.Add(NewCard(new SettingRow(_theme, L.T("Colors of the widget"), L.T("They are chosen separately, with a preview."),
            MakeButton(L.T("Customize the widget…"), () => Navigate(Section.Widget)))));
    }

    private void BuildGeneral(Stack page)
    {
        var s = _app.Settings;
        var interval = MakeCombo(AppSettings.RefreshOptions.Select(IntervalText),
            Math.Max(0, Array.IndexOf(AppSettings.RefreshOptions, s.RefreshSeconds)), 120,
            i => Change(() => s.RefreshSeconds = AppSettings.RefreshOptions[i]));
        var restartRow = new SettingRow(_theme, L.T("Restart Cheddar to apply the new language."), null,
            MakeButton(L.T("Restart Cheddar"), Program.Restart, primary: true)) { Visible = s.Language != L.Applied };
        var language = MakeCombo(L.Languages.Select(l => L.LanguageName(l.Code)),
            Math.Max(0, Array.FindIndex(L.Languages, l => l.Code == s.Language)), 200, i => Change(() =>
            {
                s.Language = L.Languages[i].Code;
                restartRow.Visible = s.Language != L.Applied;
                restartRow.Parent?.PerformLayout();
            }));
        var startup = MakeToggle(SafeStartupEnabled(), v =>
        {
            try { StartupRegistration.Set(v); }
            catch (Exception e) { MessageBox.Show(e.Message, "Cheddar", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        });
        page.Controls.Add(NewCard(
            new SettingRow(_theme, L.T("Read the battery every"), null, interval),
            new SettingRow(_theme, L.T("Language"), null, language),
            restartRow,
            new SettingRow(_theme, L.T("Start Cheddar when Windows starts"), L.T("It starts in the tray, without opening this window."), startup),
            new SettingRow(_theme, L.T("Animations"), L.T("Automatic follows the “Show animations in Windows” setting."),
                MakeCombo([L.T("Automatic"), L.T("Always on"), L.T("Off")], Math.Clamp(s.Animations, 0, 2), 170, i => Change(() => s.Animations = Motion.Mode = i))),
            new SettingRow(_theme, L.T("Show the startup animation"), null, MakeToggle(s.ShowSplash, v => Change(() => s.ShowSplash = v)))));

        // Devices
        page.Controls.Add(NewCard(
            new SettingRow(_theme, L.T("Use experimental drivers (not tested on hardware)"),
                L.T("Drivers only read the battery: they never change the mouse's settings."),
                MakeToggle(s.IncludeExperimental, v => Change(() => s.IncludeExperimental = v)))));
    }

    private void BuildWindowAndIcon(Stack page)
    {
        var s = _app.Settings;
        var primaryItems = new List<(string Id, string Name)> { ("", L.T("Automatic (lowest battery)")) };
        primaryItems.AddRange(_app.Devices.Mice.Select(m => (Id: m.Id, Name: m.DisplayName(_app.Devices.State(m.Id)))));
        var primary = MakeCombo(primaryItems.Select(i => i.Name), Math.Max(0, primaryItems.FindIndex(i => i.Id == s.PrimaryMouseId)), 240,
            i => Change(() => s.PrimaryMouseId = primaryItems[i].Id));
        var onClose = MakeCombo([L.T("Keep running in the tray"), L.T("Minimize to the taskbar"), L.T("Exit Cheddar")],
            s.CloseToTaskbar ? 1 : s.CloseToTray ? 0 : 2, 220,
            i => Change(() =>
            {
                s.CloseToTaskbar = i == 1;
                s.CloseToTray = i != 2;
            }));
        page.Controls.Add(NewCard(
            new SettingRow(_theme, L.T("Show the tray icon"), L.T("If you hide it, open Cheddar from the Start menu to see this window."),
                MakeToggle(s.ShowTrayIcon, v => Change(() => s.ShowTrayIcon = v))),
            new SettingRow(_theme, L.T("Show the percentage in the icon (instead of the filling mouse)"), null,
                MakeToggle(s.NumberInTrayIcon, v => Change(() => s.NumberInTrayIcon = v))),
            new SettingRow(_theme, L.T("Show in the icon:"), null, primary),
            new SettingRow(_theme, L.T("When closing the window"), null, onClose)));

        page.Controls.Add(NewCard(
            new SettingRow(_theme, L.T("Pin the icon so it's always visible"),
                L.T("Windows hides new tray icons behind the ^ arrow."),
                MakeButton(L.T("How to pin it"), _app.ShowPinGuide, back: _theme.Card)),
            new SettingRow(_theme, L.T("Show the battery on Cheddar's taskbar button"),
                L.T("The cheese in the icon is your battery. It turns red when it is low."),
                MakeToggle(s.ShowOnTaskbarButton, v => Change(() => s.ShowOnTaskbarButton = v)))));

    }

    private void BuildAlerts(Stack page)
    {
        var s = _app.Settings;
        var threshold = new Slider(_theme, 5, 50, 5, s.LowBatteryThreshold, v => $"{v} %", 260, L.T("Warn and turn the icon red at"));
        threshold.Changed += v => Change(() => s.LowBatteryThreshold = v);
        page.Controls.Add(NewCard(
            new SettingRow(_theme, L.T("Warn and turn the icon red at"), L.T("% or less"), threshold),
            new SettingRow(_theme, L.T("Show a Windows notification"), null,
                MakeToggle(s.LowBatteryNotification, v => Change(() => s.LowBatteryNotification = v)))));

        page.Controls.Add(NewCard(new SettingRow(_theme, L.T("Low battery alert per device"), L.T("Give each mouse or keyboard its own level."),
            MakeButton(L.T("Open"), () => Navigate(Section.Configuration)))));
    }

    private void BuildUpdates(Stack page)
    {
        var s = _app.Settings;
        _updateRow = new SettingRow(_theme, L.T("Check now"), LastCheckedText(),
            MakeButton(L.T("Check now"), () => _ = _app.CheckForUpdatesAsync(manual: true), back: _theme.Card));
        page.Controls.Add(NewCard(
            new SettingRow(_theme, L.T("Check for updates automatically (once a day)"), null,
                MakeToggle(s.CheckForUpdates, v => Change(() => s.CheckForUpdates = v))),
            _updateRow));
    }

    private static bool SafeStartupEnabled()
    {
        try { return StartupRegistration.IsEnabled; }
        catch { return false; }
    }

    private string LastCheckedText() =>
        _app.Settings.LastUpdateCheck is { } t
            ? L.T("Last checked: {0}", t.ToString("g", System.Globalization.CultureInfo.CurrentCulture))
            : L.T("Not checked yet");

    private void Change(Action apply)
    {
        apply();
        _app.SettingsChanged();
    }

    // ---- About ----

    private void BuildAbout(Stack page)
    {
        page.Controls.Add(Header(L.T("About"), null));
        var logo = new PictureBox
        {
            Image = CheddarArt.Render(this.S(88)),
            SizeMode = PictureBoxSizeMode.Zoom,
            Height = this.S(88),
            BackColor = _theme.Card,
        };
        var kind = InstallInfo.Distribution == Distribution.Installer ? L.T("installed") : L.T("portable");
        var arch = UpdateChecker.IsArm64 ? "ARM64" : "x64";
        page.Controls.Add(NewCard(
            logo,
            new TextBlock("Cheddar", Theme.Semibold(18f), _theme.Text, _theme.Card) { TextAlign = ContentAlignment.MiddleCenter },
            new TextBlock(L.T("Version {0} (beta) · {1} · {2}", UpdateChecker.CurrentVersion, kind, arch), Theme.Ui(9.5f), _theme.Muted, _theme.Card)
                { TextAlign = ContentAlignment.MiddleCenter },
            new TextBlock(L.T("Your gaming mouse's battery, always in sight. Free and open source."), Theme.Ui(10f), _theme.Text, _theme.Card)
                { TextAlign = ContentAlignment.MiddleCenter }));

        page.Controls.Add(NewCard(
            new SettingRow(_theme, L.T("GitHub repository"), L.T("Source code, releases and documentation."),
                MakeButton(L.T("Open"), () => TrayApp.Open(TrayApp.RepositoryUrl), back: _theme.Card)),
            new SettingRow(_theme, L.T("Report a problem"), L.T("Bugs, ideas and mice to add."),
                MakeButton(L.T("Open"), () => TrayApp.Open(IssuesUrl), back: _theme.Card)),
            new SettingRow(_theme, L.T("Support the project ☕"), "ko-fi.com/wachitugo",
                MakeButton("Ko-fi", () => TrayApp.Open(KofiUrl), primary: true)),
            new SettingRow(_theme, L.T("Check for updates…"), LastCheckedText(),
                MakeButton(L.T("Check now"), () => _ = _app.CheckForUpdatesAsync(manual: true), back: _theme.Card))));

        page.Controls.Add(new TextBlock(L.T("MIT License · © 2026 Wachitugo and contributors"), Theme.Ui(9f), _theme.Muted, _theme.Background));
        page.Controls.Add(MakeLink(L.T("View license"), LicenseUrl, _theme.Background));
    }
}
