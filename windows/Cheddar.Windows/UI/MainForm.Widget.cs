using Cheddar.Windows.Taskbar;

namespace Cheddar.Windows.UI;

/// <summary>The Widget section: a preview that stays in sight and, below it, style, colors, size and position.</summary>
internal sealed partial class MainForm
{
    private WidgetPreview? _preview;
    private PositionPicker? _picker;
    private SettingRow? _spotRow;
    /// <summary>Level shown only in the preview (the slider of the Widget section); <c>null</c> = the real one.</summary>
    private int? _previewLevel;

    /// <summary>Text colors: automatic first. The names are localization keys.</summary>
    private static readonly (string Hex, string Name)[] TextColors =
    [
        ("", "Automatic"), ("#FFFFFF", "White"), ("#FFC83D", "Cheese"), ("#8FD3FF", "Light blue"), ("#FFA3CB", "Pink"), ("#C9B6FF", "Lilac"), ("#A5E8C0", "Mint"),
    ];

    private static readonly (string Hex, string Name)[] BackColors =
    [
        ("", "Slate"), ("#453A54", "Grape"), ("#2F4A40", "Forest"), ("#7A3E48", "Cherry"), ("#FFD15C", "Cheese"), ("#FFF6DF", "Butter"), ("#DDEAF5", "Sky"),
    ];

    /// <summary>Title and preview, above the scrolling part.</summary>
    private void BuildPinned()
    {
        _pinned.SuspendLayout();
        foreach (Control c in _pinned.Controls.Cast<Control>().ToList()) c.Dispose();
        _pinned.Controls.Clear();
        _previewLevel = null;
        var s = _app.Settings;
        _pinned.BackColor = _theme.Background;
        var enabled = MakeToggle(s.TaskbarBadge, v => ChangeWidget(() => s.TaskbarBadge = v));
        enabled.BackColor = _theme.Background;
        enabled.AccessibleName = L.T("Show the widget");
        _pinned.Controls.Add(Header(L.T("Widget"), L.T("Your battery always in sight, on the taskbar or floating on the screen."), enabled));
        _preview = new WidgetPreview(_theme, () =>
        {
            var content = _app.CurrentWidget();
            return (content with { Percent = _previewLevel ?? content.Percent ?? 72 }, s.WidgetSpot(), s.TaskbarBadge);
        });
        _pinned.Controls.Add(_preview);
        _pinned.ResumeLayout();
    }

    /// <summary>The next visit builds the page again (other palette, DPI, or values changed from the outside).</summary>
    private void DropWidgetPage()
    {
        if (_widgetPage is null) return;
        if (_page == _widgetPage) _page = null;
        _widgetPage.Dispose();
        _widgetPage = null;
        _picker = null;
        _spotRow = null;
    }

    private void BuildWidget(Stack page)
    {
        var s = _app.Settings;
        var look = s.WidgetLook();

        // Style
        page.Controls.Add(SectionTitle(L.T("Style")));
        var styles = new WrapRow(_theme.Card);
        foreach (var (style, name) in new[]
                 {
                     (WidgetStyle.Cheese, "Cheese"), (WidgetStyle.Mouse, "Mouse"), (WidgetStyle.Battery, "Battery"),
                     (WidgetStyle.Ring, "Ring"), (WidgetStyle.NumberOnly, "Number only"),
                 })
        {
            Action<Graphics, RectangleF>? icon = style == WidgetStyle.NumberOnly ? null
                : (g, r) => WidgetRenderer.DrawIcon(g, style, r, 72, 15, _theme.Text, stale: false, _theme.Dark);
            var choice = new Choice(_theme, L.T(name), look.Style == style, _theme.Card, icon, new Size((int)WidgetRenderer.IconWidth(style, 22), 22));
            choice.CheckedChanged += (_, _) => { if (choice.Checked) ChangeWidget(() => s.WidgetStyle = (int)style); };
            styles.Controls.Add(choice);
        }
        page.Controls.Add(NewCard(
            styles,
            new SettingRow(_theme, L.T("Show the number"), L.T("Turn it off to see only the icon."),
                MakeToggle(s.WidgetShowNumber, v => ChangeWidget(() => s.WidgetShowNumber = v)))));

        // Position
        page.Controls.Add(SectionTitle(L.T("Position")));
        _picker = new PositionPicker(_theme, s.WidgetSpot(), spot => ChangeWidget(() =>
        {
            s.TaskbarWidgetPosition = (int)spot.Position;
            s.WidgetX = spot.X;
            s.WidgetY = spot.Y;
            s.WidgetScreen = spot.Screen;
        }));
        _spotRow = new SettingRow(_theme, L.T("Click a place, or drag the widget itself wherever you like."), PositionPicker.NameOf(_picker.Spot.Position), null);
        page.Controls.Add(NewCard(
            _spotRow,
            _picker,
            new SettingRow(_theme, L.T("On every screen"), L.T("Also on your other monitors."),
                MakeToggle(s.TaskbarBadgeAllScreens, v => ChangeWidget(() => s.TaskbarBadgeAllScreens = v))),
            new SettingRow(_theme, L.T("Lock the position"), L.T("So you don't move it by accident."),
                MakeToggle(s.WidgetLocked, v => ChangeWidget(() => s.WidgetLocked = v)))));

        // Colors
        page.Controls.Add(SectionTitle(L.T("Colors")));
        var backgrounds = new WrapRow(_theme.Card);
        foreach (var (background, name) in new[]
                 {
                     (WidgetBackground.Solid, "Solid"), (WidgetBackground.Translucent, "Translucent"), (WidgetBackground.None, "No background"),
                 })
        {
            var choice = new Choice(_theme, L.T(name), look.Background == background, _theme.Card);
            choice.CheckedChanged += (_, _) => { if (choice.Checked) ChangeWidget(() => s.WidgetBackground = (int)background); };
            backgrounds.Controls.Add(choice);
        }
        page.Controls.Add(NewCard(
            new SettingRow(_theme, L.T("Background"), L.T("The widget keeps its own color on any taskbar. Without a background, the automatic text adapts to the taskbar."), null),
            backgrounds,
            ColorRow(BackColors, s.WidgetBackColor, WidgetRenderer.DefaultBack, v => s.WidgetBackColor = v),
            new SettingRow(_theme, L.T("Text"), null, null),
            ColorRow(TextColors, s.TaskbarBadgeColor, null, v => s.TaskbarBadgeColor = v),
            new SettingRow(_theme, L.T("Color the number by level"), L.T("Green, orange or red. Low battery is always red."),
                MakeToggle(s.TaskbarBadgeColorByLevel, v => ChangeWidget(() => s.TaskbarBadgeColorByLevel = v)))));

        // Size
        page.Controls.Add(SectionTitle(L.T("Size")));
        var size = new Slider(_theme, 80, 140, 5, s.TaskbarBadgeSize, v => $"{v} %", 280, L.T("Size"));
        size.Changed += v => ChangeWidget(() => s.TaskbarBadgeSize = v);
        var level = new Slider(_theme, 1, 100, 1, _app.CurrentWidget().Percent ?? 72, v => $"{v} %", 280, L.T("Try another level"));
        level.Changed += v =>
        {
            _previewLevel = v;
            _preview?.Invalidate();
        };
        page.Controls.Add(NewCard(
            new SettingRow(_theme, L.T("Size"), null, size),
            new SettingRow(_theme, L.T("Try another level"), L.T("Only in the preview: see how it looks with less battery."), level)));

        page.Controls.Add(new WrapRow(_theme.Background, MakeButton(L.T("Reset the widget"), () =>
        {
            ChangeWidget(s.ResetWidget);
            BeginInvoke(() => Dissolve.Play(this, ClientRectangle, 240, 0, () => RebuildKeepingScroll(Section.Widget)));
        }, back: _theme.Background)));
    }

    /// <summary>Swatches plus one to choose any color.</summary>
    /// <param name="automatic">Color of the first swatch; <c>null</c> draws it as automatic.</param>
    private WrapRow ColorRow((string Hex, string Name)[] colors, string current, Color? automatic, Action<string> apply)
    {
        var row = new WrapRow(_theme.Card) { Gap = 4 };
        var custom = current.Length > 0 && colors.All(c => !c.Hex.Equals(current, StringComparison.OrdinalIgnoreCase));
        var more = new ColorDot(_theme, custom ? AppSettings.ParseColor(current) : null, L.T("Choose any color…"), custom, _theme.Card, more: true) { AutoCheck = false };
        foreach (var (hex, name) in colors)
        {
            var chosen = !custom && hex.Equals(current, StringComparison.OrdinalIgnoreCase);
            var dot = new ColorDot(_theme, hex.Length == 0 ? automatic : AppSettings.ParseColor(hex), L.T(name), chosen, _theme.Card);
            dot.CheckedChanged += (_, _) =>
            {
                if (!dot.Checked) return;
                // WinForms only unchecks the siblings with AutoCheck.
                more.Checked = false;
                ChangeWidget(() => apply(hex));
            };
            row.Controls.Add(dot);
        }
        more.Click += (_, _) =>
        {
            using var dialog = new ColorDialog { FullOpen = true, Color = AppSettings.ParseColor(current) ?? automatic ?? Color.White };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            ChangeWidget(() => apply($"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}"));
            BeginInvoke(() => RebuildKeepingScroll(Section.Widget));
        };
        row.Controls.Add(more);
        // One for the whole row: each ToolTip is a window, and 16 of them made the section slow to open.
        var tip = new ToolTip();
        foreach (Control dot in row.Controls) tip.SetToolTip(dot, dot.AccessibleName);
        row.Disposed += (_, _) => tip.Dispose();
        return row;
    }

    private void ChangeWidget(Action apply)
    {
        Change(apply);
        _preview?.Invalidate();
        ShowSpot();
    }

    private void ShowSpot()
    {
        if (_picker is null) return;
        _spotRow?.SetDescription(PositionPicker.NameOf(_picker.Spot.Position));
    }

    /// <summary>The user dragged the widget itself: the picker and the preview follow it.</summary>
    internal void WidgetMoved()
    {
        if (IsDisposed || _picker is null) return;
        _picker.Spot = _app.Settings.WidgetSpot();
        _preview?.Invalidate();
        ShowSpot();
    }

    private void RebuildKeepingScroll(Section section)
    {
        var scroll = _content.Offset;
        if (section == Section.Widget) DropWidgetPage();
        ShowSection(section);
        _content.Offset = scroll;
    }
}
