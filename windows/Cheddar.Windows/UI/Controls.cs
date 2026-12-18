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

    private (string Text, Font Font, int Width, int Dpi, int Height)? _measured;

    public int HeightFor(int width)
    {
        if (string.IsNullOrEmpty(Text)) return 0;
        // Every layout pass asks several times: measuring text is what makes opening a section slow.
        if (_measured is { } m && m.Text == Text && m.Font == Font && m.Width == width && m.Dpi == DeviceDpi) return m.Height;
        var height = TextRenderer.MeasureText(Text, Font, new Size(Math.Max(1, width), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2;
        _measured = (Text, Font, width, DeviceDpi, height);
        return height;
    }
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

/// <summary>
/// Scrolls one page with a thin bar of Cheddar's own colors (the Windows one is black or white, whatever the palette).
/// Keyboard focus and the wheel work as usual.
/// </summary>
internal sealed class ScrollView : Panel, IMessageFilter
{
    private readonly Bar _bar;
    private readonly Motion _glide;
    private readonly HashSet<Control> _known = [];
    private Control? _page;
    private int _offset;
    private int _target;

    public ScrollView()
    {
        DoubleBuffered = true;
        _bar = new Bar(this);
        _glide = new Motion(this, 260, 0, () =>
        {
            _offset = (int)Math.Round(_glide!.Value);
            Arrange();
        }, moves: true);
        Controls.Add(_bar);
        Application.AddMessageFilter(this);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Application.RemoveMessageFilter(this);
        base.Dispose(disposing);
    }

    public void SetTheme(Theme theme) => _bar.Theme = theme;

    public void Show(Control page)
    {
        if (_page is not null) _page.SizeChanged -= PageResized;
        _page = page;
        Offset = 0;
        page.SizeChanged += PageResized;
        // Already laid out at its width: creating the windows of its controls must not do it all over again.
        var stacks = Descendants(page).Prepend(page).Where(c => c.HasChildren).ToList();
        stacks.ForEach(c => c.SuspendLayout());
        Controls.Add(page);
        stacks.ForEach(c => c.ResumeLayout(false));
        // A page that comes back already has them.
        if (_known.Add(page))
        {
            page.Disposed += (_, _) => _known.Remove(page);
            foreach (var control in Descendants(page)) control.GotFocus += (_, _) => Reveal(control);
        }
        Arrange();
    }

    /// <summary>Takes the page out without destroying it, to show it again later.</summary>
    public void Take(Control page)
    {
        page.SizeChanged -= PageResized;
        Controls.Remove(page);
        if (_page == page) _page = null;
    }

    private static IEnumerable<Control> Descendants(Control c) => c.Controls.Cast<Control>().SelectMany(x => Descendants(x).Prepend(x));

    private int Range => Math.Max(0, (_page?.Height ?? 0) - Height);

    public int Offset
    {
        get => _offset;
        set
        {
            _target = Math.Clamp(value, 0, Range);
            _glide.Jump(_target);
        }
    }

    /// <summary>Scrolls softly; several wheel steps in a row add up.</summary>
    private void Glide(int by)
    {
        if (!_glide.Running) Offset = _offset;
        _target = Math.Clamp(_target + by, 0, Range);
        _glide.To(_target);
    }

    private void PageResized(object? sender, EventArgs e) => Arrange();

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Arrange();
    }

    private void Arrange()
    {
        _offset = Math.Clamp(_offset, 0, Range);
        if (_page is { IsDisposed: false }) _page.Location = new Point(0, -_offset);
        _bar.Visible = Range > 0;
        _bar.SetBounds(Width - this.S(14), 0, this.S(14), Height);
        _bar.BringToFront();
        _bar.Invalidate();
    }

    /// <summary>Keyboard: the control that gets the focus scrolls into view.</summary>
    private void Reveal(Control control)
    {
        if (MouseButtons != MouseButtons.None || !control.IsHandleCreated) return;
        var r = RectangleToClient(control.RectangleToScreen(control.ClientRectangle));
        var margin = this.S(24);
        if (r.Top < margin) Glide(r.Top - margin);
        else if (r.Bottom > Height - margin) Glide(Math.Min(r.Bottom - Height + margin, r.Top - margin));
    }

    /// <summary>The wheel scrolls the page wherever the pointer is over it, without clicking it first.</summary>
    bool IMessageFilter.PreFilterMessage(ref Message m)
    {
        const int WM_MOUSEWHEEL = 0x020A;
        if (m.Msg != WM_MOUSEWHEEL || Range == 0 || !Visible || !IsHandleCreated) return false;
        if (FromHandle(m.HWnd)?.FindForm() is not { } form || form != FindForm()) return false;
        if (!RectangleToScreen(ClientRectangle).Contains(MousePosition)) return false;
        var delta = (short)((long)m.WParam >> 16);
        Glide(-(int)(delta / 120f * Math.Max(1, SystemInformation.MouseWheelScrollLines) * this.S(26)));
        return true;
    }

    private sealed class Bar : Control
    {
        private readonly ScrollView _view;
        private Theme _theme = Theme.Current();
        private bool _hover;
        private int? _grab;

        public Bar(ScrollView view)
        {
            _view = view;
            TabStop = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.Selectable, false);
        }

        public Theme Theme
        {
            set { _theme = value; BackColor = value.Background; Invalidate(); }
        }

        private Rectangle Thumb
        {
            get
            {
                var total = Math.Max(1, _view.Range + Height);
                var height = Math.Max(this.S(36), Height * Height / total);
                return new Rectangle(0, (int)((Height - height) * (_view._offset / (float)Math.Max(1, _view.Range))), Width, height);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _grab = null; Invalidate(); base.OnMouseUp(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            var thumb = Thumb;
            if (thumb.Contains(e.Location)) _grab = e.Y - thumb.Y;
            else _view.Glide(e.Y < thumb.Y ? -Height * 9 / 10 : Height * 9 / 10);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_grab is not { } grab) return;
            _view.Offset = (int)((e.Y - grab) / (float)Math.Max(1, Height - Thumb.Height) * _view.Range);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Brushwork.Prepare(g);
            var active = _hover || _grab is not null;
            var width = this.Sf(active ? 7 : 4);
            var t = Thumb;
            using var path = Px.Rounded(new RectangleF(Width - this.Sf(3) - width, t.Y + this.Sf(3), width, t.Height - this.Sf(6)), width / 2);
            using var brush = new SolidBrush(active ? _theme.Muted : _theme.Track);
            g.FillPath(brush, path);
        }
    }
}

/// <summary>Cards in columns of the same height: two when they fit, one in a narrow window or when there is only one card.</summary>
internal sealed class CardGrid : Panel, IFlexHeight
{
    private const int Gap = 14;
    private const int MinColumn = 270;

    private int Columns(int width) => Math.Clamp((width + this.S(Gap)) / this.S(MinColumn + Gap), 1, Math.Clamp(Controls.Count, 1, 2));

    private int RowHeight => Controls.Count == 0 ? 0 : Controls.Cast<Control>().Max(c => ((IFlexHeight)c).HeightFor(0));

    public int HeightFor(int width)
    {
        var rows = (Controls.Count + Columns(width) - 1) / Columns(width);
        return rows * RowHeight + Math.Max(0, rows - 1) * this.S(Gap);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        var columns = Columns(Width);
        var width = (Width - (columns - 1) * this.S(Gap)) / columns;
        for (var i = 0; i < Controls.Count; i++)
            Controls[i].SetBounds(i % columns * (width + this.S(Gap)), i / columns * (RowHeight + this.S(Gap)), width, RowHeight);
    }
}

/// <summary>On/off switch drawn like the Windows 11 toggle. It is still a CheckBox for keyboard and screen readers.</summary>
internal sealed class ToggleSwitch : CheckBox
{
    private readonly Theme _theme;
    private readonly Motion _on;

    public ToggleSwitch(Theme theme, bool value)
    {
        _theme = theme;
        _on = new Motion(this, 200, value ? 1 : 0, moves: true);
        Checked = value;
        AutoSize = false;
        Size = new Size(this.S(44), this.S(22));
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Cursor = Cursors.Hand;
        BackColor = theme.Card;
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        _on.To(Checked ? 1 : 0);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(1, 1, Width - 3, Height - 3);
        using var track = Px.Rounded(rect, rect.Height / 2);
        var on = _on.Value;
        var trackColor = Brushwork.Blend(_theme.Card, _theme.Accent, on);
        if (!Enabled) trackColor = Color.FromArgb(110, trackColor);
        using (var fill = new SolidBrush(trackColor)) g.FillPath(fill, track);
        using (var pen = new Pen(Brushwork.Blend(_theme.Muted, _theme.Accent, on), Math.Max(1f, this.Sf(1)))) g.DrawPath(pen, track);
        var knob = rect.Height - this.Sf(8);
        var x = rect.X + this.Sf(4) + (rect.Width - knob - this.Sf(8)) * on;
        var knobColor = Brushwork.Blend(_theme.Muted, _theme.AccentText, on);
        using (var brush = new SolidBrush(Enabled ? knobColor : Color.FromArgb(120, knobColor)))
            g.FillEllipse(brush, x, rect.Y + this.Sf(4), knob, knob);
        if (Focused && ShowFocusCues)
        {
            using var focus = new Pen(_theme.Text) { DashStyle = DashStyle.Dot };
            g.DrawPath(focus, track);
        }
    }
}

/// <summary>The highlight of the sidebar: one pill that slides between the entries, each of which paints its part.</summary>
internal sealed class NavHighlight
{
    private readonly List<NavButton> _buttons = [];
    private Motion? _top;

    public float Top => _top?.Value ?? -1000;

    public void Add(NavButton button) => _buttons.Add(button);

    public void Select(NavButton button)
    {
        foreach (var b in _buttons) b.Selected = b == button;
        if (_top is not null)
        {
            _top.To(button.Top);
            return;
        }
        _top = new Motion(button.Parent!, 260, button.Top, () => _buttons.ForEach(b => b.Invalidate()), moves: true);
        _buttons.ForEach(b => b.Invalidate());
    }
}

/// <summary>Sidebar entry: icon glyph + text, highlighted when selected.</summary>
internal sealed class NavButton : Control
{
    private readonly Theme _theme;
    private readonly string _glyph;
    private readonly NavHighlight _highlight;
    private readonly Motion _hover;
    private bool _selected;

    public NavButton(Theme theme, string glyph, string text, NavHighlight highlight)
    {
        _theme = theme;
        _highlight = highlight;
        _hover = new Motion(this, 140);
        highlight.Add(this);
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

    protected override void OnMouseEnter(EventArgs e) { _hover.To(1); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover.To(0); base.OnMouseLeave(e); }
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
        if (_hover.Value > 0)
        {
            using var path = Px.Rounded(rect, this.Sf(8));
            using var fill = new SolidBrush(Brushwork.Blend(BackColor, _theme.Hover, _hover.Value));
            g.FillPath(fill, path);
        }
        var pill = rect with { Y = rect.Y + _highlight.Top - Top };
        var covered = Math.Clamp(1 - Math.Abs(pill.Y - rect.Y) / rect.Height, 0, 1);
        if (covered > 0)
        {
            using var path = Px.Rounded(pill, this.Sf(8));
            using var fill = new SolidBrush(_theme.Accent);
            g.FillPath(fill, path);
        }
        var ink = Brushwork.Blend(_theme.Text, _theme.AccentText, covered);
        using var icons = Theme.Icons(11.5f);
        using var font = _selected ? Theme.Semibold(10f) : Theme.Ui(10f);
        var iconRect = new Rectangle((int)(rect.X + this.Sf(14)), 0, this.S(22), Height);
        TextRenderer.DrawText(g, _glyph, icons, iconRect, ink, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
        var textRect = new Rectangle(iconRect.Right + this.S(12), 0, Width - iconRect.Right - this.S(16), Height);
        TextRenderer.DrawText(g, Text, font, textRect, ink, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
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
    private readonly Motion _level;
    private DeviceView _view;

    public DeviceCard(Theme theme, DeviceView view, Func<int> threshold)
    {
        _level = new Motion(this, 700, view.Percent ?? 0, moves: true);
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
        set
        {
            _view = value;
            UpdateAccessibility();
            _level.To(value.Percent ?? 0);
            Invalidate();
        }
    }

    /// <summary>Fills the bar and the cheese from empty (when the section opens).</summary>
    public void Reveal(int delay)
    {
        if (!Motion.Full) return;
        _level.Jump(0);
        _level.To(_view.Percent ?? 0, delay);
    }

    private void UpdateAccessibility()
    {
        AccessibleName = _view.Name;
        AccessibleDescription = _view.Percent is { } p ? $"{p} %" : "--";
    }

    public int HeightFor(int width) => this.S(184);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        Brushwork.Box(g, ClientRectangle, this.Sf(12), _theme.Card, _theme.CardBorder);

        var pad = this.S(20);
        var v = _view;
        var threshold = _threshold();
        var level = v.Percent is { } p ? _theme.BatteryColor(p, threshold, v.Charging == true) : _theme.Muted;

        // Picture: Cheddar's mouse with its cheese, a keyboard, or a generic device.
        var picture = new Rectangle(pad, pad, this.S(44), this.S(44));
        using (var soft = new SolidBrush(_theme.Input))
        using (var tile = Px.Rounded(picture, this.Sf(11))) g.FillPath(soft, tile);
        if (v.Kind == DeviceKind.Mouse)
        {
            Taskbar.WidgetRenderer.DrawCheese(g, RectangleF.Inflate(picture, -this.Sf(6), -this.Sf(6)), v.Percent, threshold, v.Stale, _level.Value / 100f);
        }
        else
        {
            using var glyph = Theme.Icons(16f);
            TextRenderer.DrawText(g, v.Kind == DeviceKind.Keyboard ? Theme.GlyphKeyboard : Theme.GlyphDevice, glyph, picture, _theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        const TextFormatFlags oneLine = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        using var nameFont = Theme.Semibold(11.5f);
        using var small = Theme.Ui(9f);

        // Status (Verified / Experimental).
        var pillText = L.T(v.Status.Title());
        var pillSize = TextRenderer.MeasureText(g, pillText, small, Size.Empty, TextFormatFlags.NoPadding);
        var pill = new RectangleF(Width - pad - pillSize.Width - this.S(16), picture.Bottom + this.S(22), pillSize.Width + this.S(16), pillSize.Height + this.S(4));
        var pillColor = v.Status == DriverStatus.Verified ? _theme.Good : _theme.Warning;
        using (var pillPath = Px.Rounded(pill, pill.Height / 2))
        using (var pillFill = new SolidBrush(Brushwork.Blend(_theme.Card, pillColor, 0.22f))) g.FillPath(pillFill, pillPath);
        TextRenderer.DrawText(g, pillText, small, Rectangle.Round(pill), _theme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        // Name and details.
        var left = picture.Right + this.S(14);
        var nameHeight = TextRenderer.MeasureText(g, "Ag", nameFont).Height;
        TextRenderer.DrawText(g, v.Name, nameFont, new Rectangle(left, pad - this.S(1), Width - pad - left, nameHeight), _theme.Text, oneLine);
        TextRenderer.DrawText(g, $"{v.Brand} · {v.Identifier}", small,
            new Rectangle(left, pad + nameHeight + this.S(1), Width - pad - left, this.S(18)), _theme.Muted, oneLine);

        // Percentage and bar.
        using var big = Theme.Semibold(26f);
        TextRenderer.DrawText(g, v.Percent is { } value ? $"{value} %" : "--", big, new Point(pad - this.S(2), picture.Bottom + this.S(8)),
            v.Stale ? _theme.Muted : _theme.Text, TextFormatFlags.NoPadding);
        var bar = new RectangleF(pad, Height - this.S(48), Width - pad * 2, this.S(7));
        using (var track = Px.Rounded(bar, bar.Height / 2))
        using (var trackBrush = new SolidBrush(_theme.Track))
            g.FillPath(trackBrush, track);
        if (v.Percent is > 0)
        {
            var filled = bar with { Width = Math.Max(bar.Height, bar.Width * Math.Clamp(_level.Value, 0, 100) / 100f) };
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
        TextRenderer.DrawText(g, string.Join("  ·  ", footer), small, new Rectangle(pad, Height - this.S(33), Width - pad * 2, this.S(18)), _theme.Muted, oneLine);
    }
}
