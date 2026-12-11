using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Cheddar.Core;

namespace Cheddar.Windows.UI;

/// <summary>A control whose height depends on the width it gets (wrapped text, cards…).</summary>
internal interface IFlexHeight
{
    int HeightFor(int width);
}

internal static class Px
{
    public static int S(this Control control, int logical) => (int)Math.Round(logical * control.DeviceDpi / 96f);
    public static float Sf(this Control control, float logical) => logical * control.DeviceDpi / 96f;

    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var d = Math.Max(1f, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

/// <summary>Vertical stack: every visible child gets the full width, one below the other.</summary>
internal class Stack : Panel, IFlexHeight
{
    public int Gap { get; set; } = 12;

    public Stack()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
    }

    public int HeightFor(int width)
    {
        var inner = width - Padding.Horizontal;
        var y = Padding.Top;
        var visible = 0;
        foreach (Control c in Controls)
        {
            if (!c.Visible) continue;
            y += ChildHeight(c, inner) + (visible++ > 0 ? this.S(Gap) : 0);
        }
        return y + Padding.Bottom;
    }

    private static int ChildHeight(Control c, int width) =>
        c is IFlexHeight flex ? flex.HeightFor(width) : c.AutoSize ? c.GetPreferredSize(new Size(width, 0)).Height : c.Height;

    protected override void OnLayout(LayoutEventArgs e)
    {
        var inner = ClientSize.Width - Padding.Horizontal;
        var y = Padding.Top;
        var first = true;
        foreach (Control c in Controls)
        {
            if (!c.Visible) continue;
            if (!first) y += this.S(Gap);
            first = false;
            var h = ChildHeight(c, inner);
            c.SetBounds(Padding.Left, y, inner, h);
            y += h;
        }
        var total = y + Padding.Bottom;
        if (Height != total) Height = total;
    }
}

/// <summary>A rounded card with a thin border, like the groups of Windows 11 Settings.</summary>
internal sealed class Card : Stack
{
    private readonly Theme _theme;

    public Card(Theme theme)
    {
        _theme = theme;
        BackColor = theme.Background;
        Gap = 10;
        Padding = new Padding(this.S(20), this.S(16), this.S(20), this.S(16));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Px.Rounded(rect, this.Sf(8));
        using (var fill = new SolidBrush(_theme.Card)) g.FillPath(fill, path);
        using var pen = new Pen(_theme.CardBorder);
        g.DrawPath(pen, path);
    }
}

/// <summary>Label that wraps to the width it gets.</summary>
internal sealed class TextBlock : Label, IFlexHeight
{
    public TextBlock(string text, Font font, Color color, Color back)
    {
        Text = text;
        Font = font;
        ForeColor = color;
        BackColor = back;
        AutoSize = false;
        UseMnemonic = false;
    }

    public int HeightFor(int width) =>
        string.IsNullOrEmpty(Text) ? 0 :
        TextRenderer.MeasureText(Text, Font, new Size(Math.Max(1, width), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2;
}

/// <summary>A row of a settings card: title and description on the left, a control on the right.</summary>
internal sealed class SettingRow : Control, IFlexHeight
{
    private readonly TextBlock _title;
    private readonly TextBlock? _description;
    private readonly Control? _control;

    /// <param name="header">Page header style: big title on the page background.</param>
    public SettingRow(Theme theme, string title, string? description, Control? control, bool header = false)
    {
        var back = header ? theme.Background : theme.Card;
        BackColor = back;
        _title = new TextBlock(title, header ? Theme.Semibold(20f) : Theme.Ui(10f), theme.Text, back);
        Controls.Add(_title);
        if (!string.IsNullOrEmpty(description))
        {
            _description = new TextBlock(description, header ? Theme.Ui(10f) : Theme.Ui(8.75f), theme.Muted, back);
            Controls.Add(_description);
        }
        if (control is not null)
        {
            _control = control;
            Controls.Add(control);
        }
    }

    public void SetDescription(string text)
    {
        if (_description is null) return;
        _description.Text = text;
        Parent?.PerformLayout();
    }

    private int ControlWidth => _control is null ? 0 : (_control.AutoSize ? _control.GetPreferredSize(Size.Empty).Width : _control.Width);
    private int ControlHeight => _control is null ? 0 : (_control.AutoSize ? _control.GetPreferredSize(Size.Empty).Height : _control.Height);
    private int TextWidth(int width) => Math.Max(this.S(120), width - (_control is null ? 0 : ControlWidth + this.S(24)));

    public int HeightFor(int width)
    {
        var tw = TextWidth(width);
        var text = _title.HeightFor(tw) + (_description?.HeightFor(tw) ?? 0);
        return Math.Max(text, ControlHeight) + this.S(4);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        var tw = TextWidth(Width);
        var th = _title.HeightFor(tw);
        var dh = _description?.HeightFor(tw) ?? 0;
        var textTop = Math.Max(0, (Height - th - dh) / 2);
        _title.SetBounds(0, textTop, tw, th);
        _description?.SetBounds(0, textTop + th, tw, dh);
        if (_control is not null)
        {
            var cw = ControlWidth;
            var ch = ControlHeight;
            _control.SetBounds(Width - cw, (Height - ch) / 2, cw, ch);
        }
    }
}

/// <summary>On/off switch drawn like the Windows 11 toggle. It is still a CheckBox for keyboard and screen readers.</summary>
internal sealed class ToggleSwitch : CheckBox
{
    private readonly Theme _theme;

    public ToggleSwitch(Theme theme, bool value)
    {
        _theme = theme;
        Checked = value;
        AutoSize = false;
        Size = new Size(this.S(44), this.S(22));
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Cursor = Cursors.Hand;
        BackColor = theme.Card;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(1, 1, Width - 3, Height - 3);
        using var track = Px.Rounded(rect, rect.Height / 2);
        var on = Checked;
        var enabled = Enabled;
        var trackColor = on ? Theme.Accent : _theme.Card;
        if (!enabled) trackColor = Color.FromArgb(110, trackColor);
        using (var fill = new SolidBrush(trackColor)) g.FillPath(fill, track);
        if (!on)
        {
            using var pen = new Pen(_theme.Muted, Math.Max(1f, this.Sf(1)));
            g.DrawPath(pen, track);
        }
        var knob = rect.Height - this.Sf(8);
        var x = on ? rect.Right - knob - this.Sf(4) : rect.X + this.Sf(4);
        var knobColor = on ? Theme.AccentText : _theme.Muted;
        using (var brush = new SolidBrush(enabled ? knobColor : Color.FromArgb(120, knobColor)))
            g.FillEllipse(brush, x, rect.Y + this.Sf(4), knob, knob);
        if (Focused && ShowFocusCues)
        {
            using var focus = new Pen(_theme.Text) { DashStyle = DashStyle.Dot };
            g.DrawPath(focus, track);
        }
    }
}

/// <summary>Sidebar entry: icon glyph + text, highlighted when selected.</summary>
internal sealed class NavButton : Control
{
    private readonly Theme _theme;
    private readonly string _glyph;
    private bool _selected;
    private bool _hover;

    public NavButton(Theme theme, string glyph, string text)
    {
        _theme = theme;
        _glyph = glyph;
        Text = text;
        AccessibleName = text;
        AccessibleRole = AccessibleRole.PageTab;
        Height = this.S(40);
        Cursor = Cursors.Hand;
        TabStop = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
        BackColor = theme.Sidebar;
        ForeColor = theme.Text;
    }

    public bool Selected
    {
        get => _selected;
        set { _selected = value; Invalidate(); }
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space) OnClick(EventArgs.Empty);
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var rect = new RectangleF(this.Sf(4), this.Sf(2), Width - this.Sf(8), Height - this.Sf(4));
        if (_selected || _hover)
        {
            using var path = Px.Rounded(rect, this.Sf(6));
            using var fill = new SolidBrush(_selected ? _theme.Selected : _theme.Hover);
            g.FillPath(fill, path);
        }
        if (_selected)
        {
            using var bar = Px.Rounded(new RectangleF(rect.X, rect.Y + rect.Height * 0.28f, this.Sf(3), rect.Height * 0.44f), this.Sf(1.5f));
            using var accent = new SolidBrush(Theme.Accent);
            g.FillPath(accent, bar);
        }
        using var icons = Theme.Icons(11.5f);
        using var font = _selected ? Theme.Semibold(10f) : Theme.Ui(10f);
        var iconRect = new Rectangle((int)(rect.X + this.Sf(14)), 0, this.S(22), Height);
        TextRenderer.DrawText(g, _glyph, icons, iconRect, _theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
        var textRect = new Rectangle(iconRect.Right + this.S(12), 0, Width - iconRect.Right - this.S(16), Height);
        TextRenderer.DrawText(g, Text, font, textRect, _theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        if (Focused && ShowFocusCues)
        {
            using var pen = new Pen(_theme.Text) { DashStyle = DashStyle.Dot };
            g.DrawRectangle(pen, Rectangle.Round(rect));
        }
    }
}

/// <summary>Everything a device card shows; built from <see cref="DetectedMouse"/> + <see cref="MouseState"/>.</summary>
internal sealed record DeviceView(string Id, string Name, string Brand, string Identifier, DriverStatus Status,
    int? Percent, bool? Charging, bool Stale, DateTime? Updated, DeviceKind Kind = DeviceKind.Mouse, string? HelpUrl = null);

/// <summary>One mouse or keyboard: icon, name, brand, big percentage and a progress bar colored by level.</summary>
internal sealed class DeviceCard : Control, IFlexHeight
{
    private readonly Theme _theme;
    private readonly Func<int> _threshold;
    private DeviceView _view;

    public DeviceCard(Theme theme, DeviceView view, Func<int> threshold)
    {
        _theme = theme;
        _view = view;
        _threshold = threshold;
        BackColor = theme.Background;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        UpdateAccessibility();
    }

    public DeviceView View
    {
        get => _view;
        set { _view = value; UpdateAccessibility(); Invalidate(); }
    }

    private void UpdateAccessibility()
    {
        AccessibleName = _view.Name;
        AccessibleDescription = _view.Percent is { } p ? $"{p} %" : "--";
    }

    public int HeightFor(int width) => this.S(124);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var card = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var path = Px.Rounded(card, this.Sf(8)))
        {
            using var fill = new SolidBrush(_theme.Card);
            g.FillPath(fill, path);
            using var pen = new Pen(_theme.CardBorder);
            g.DrawPath(pen, path);
        }

        var pad = this.S(20);
        var v = _view;
        var threshold = _threshold();
        var level = v.Percent is { } p ? Theme.BatteryColor(p, threshold, v.Charging == true) : _theme.Muted;

        // Icon in a soft circle tinted with the level color.
        var icon = new Rectangle(pad, pad, this.S(48), this.S(48));
        using (var circle = new SolidBrush(Color.FromArgb(_theme.Dark ? 60 : 40, level))) g.FillEllipse(circle, icon);
        using (var glyph = Theme.Icons(18f))
            TextRenderer.DrawText(g, v.Kind == DeviceKind.Keyboard ? Theme.GlyphKeyboard : Theme.GlyphMouse, glyph, icon, _theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        // Percentage on the right.
        using var big = Theme.Semibold(22f);
        var pct = v.Percent is { } value ? $"{value} %" : "--";
        var pctSize = TextRenderer.MeasureText(g, pct, big, Size.Empty, TextFormatFlags.NoPadding);
        var pctRect = new Rectangle(Width - pad - pctSize.Width, pad - this.S(2), pctSize.Width, pctSize.Height);
        TextRenderer.DrawText(g, pct, big, pctRect, v.Stale ? _theme.Muted : _theme.Text, TextFormatFlags.NoPadding);

        // Name and details.
        var left = icon.Right + this.S(16);
        var textWidth = Math.Max(this.S(60), pctRect.Left - left - this.S(12));
        using var nameFont = Theme.Semibold(11.5f);
        using var small = Theme.Ui(9f);
        var nameHeight = TextRenderer.MeasureText(g, "Ag", nameFont).Height;
        TextRenderer.DrawText(g, v.Name, nameFont, new Rectangle(left, pad - this.S(2), textWidth, nameHeight), _theme.Text,
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        var subtitle = $"{v.Brand} · {v.Identifier}";
        var subTop = pad - this.S(2) + nameHeight + this.S(2);
        TextRenderer.DrawText(g, subtitle, small, new Rectangle(left, subTop, textWidth, this.S(18)), _theme.Muted,
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

        // Status pill (Verified / Experimental).
        var pillText = L.T(v.Status.Title());
        var pillSize = TextRenderer.MeasureText(g, pillText, small, Size.Empty, TextFormatFlags.NoPadding);
        var subWidth = Math.Min(textWidth, TextRenderer.MeasureText(g, subtitle, small, Size.Empty, TextFormatFlags.NoPadding).Width);
        var pill = new RectangleF(left + subWidth + this.S(10), subTop - this.S(1), pillSize.Width + this.S(14), pillSize.Height + this.S(2));
        if (pill.Right < pctRect.Left)
        {
            var pillColor = v.Status == DriverStatus.Verified ? Theme.Good : Theme.Warning;
            using var pillPath = Px.Rounded(pill, pill.Height / 2);
            using var pillFill = new SolidBrush(Color.FromArgb(_theme.Dark ? 70 : 45, pillColor));
            g.FillPath(pillFill, pillPath);
            TextRenderer.DrawText(g, pillText, small, Rectangle.Round(pill), _theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        // Progress bar.
        var barTop = icon.Bottom + this.S(12);
        var bar = new RectangleF(pad, barTop, Width - pad * 2, this.S(6));
        using (var track = Px.Rounded(bar, bar.Height / 2))
        using (var trackBrush = new SolidBrush(_theme.Track))
            g.FillPath(trackBrush, track);
        if (v.Percent is { } fillPercent && fillPercent > 0)
        {
            var filled = new RectangleF(bar.X, bar.Y, Math.Max(bar.Height, bar.Width * Math.Clamp(fillPercent, 0, 100) / 100f), bar.Height);
            using var fillPath = Px.Rounded(filled, bar.Height / 2);
            using var fillBrush = new SolidBrush(v.Stale ? Color.FromArgb(120, level) : level);
            g.FillPath(fillBrush, fillPath);
        }

        // Footer: last reading, charging, asleep.
        var footer = new List<string>();
        if (v.Charging == true) footer.Add(L.T("charging ⚡"));
        if (v.Stale) footer.Add(L.T("asleep"));
        if (v.HelpUrl is not null && v.Percent is null) footer.Add(L.T("Battery not supported yet"));
        else footer.Add(v.Updated is { } updated ? L.T("Last reading: {0}", updated.ToString("t", System.Globalization.CultureInfo.CurrentCulture)) : L.T("Waiting for the first reading…"));
        TextRenderer.DrawText(g, string.Join("  ·  ", footer), small, new Rectangle(pad, (int)bar.Bottom + this.S(8), Width - pad * 2, this.S(18)),
            _theme.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
    }
}
