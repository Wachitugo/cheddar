using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Cheddar.Windows.UI;

/// <summary>Painting shared by Cheddar's own inputs.</summary>
internal static class Brushwork
{
    public static void Prepare(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
    }

    public static void Box(Graphics g, RectangleF r, float radius, Color fill, Color border, float width = 1f)
    {
        r = RectangleF.Inflate(r, -width / 2, -width / 2);
        using var path = Px.Rounded(r, radius);
        using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
        using var pen = new Pen(border, width);
        g.DrawPath(pen, path);
    }

    public static Color Blend(Color a, Color b, float amount) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * amount), (int)(a.G + (b.G - a.G) * amount), (int)(a.B + (b.B - a.B) * amount));
}

/// <summary>Rounded push button. It is still a Button for keyboard and screen readers.</summary>
internal sealed class CheddarButton : Button
{
    private readonly Theme _theme;
    private readonly bool _primary;
    private readonly Motion _hover;
    private bool _down;

    /// <param name="back">Color behind the rounded corners.</param>
    public CheddarButton(Theme theme, string text, bool primary, Color back)
    {
        _theme = theme;
        _primary = primary;
        _hover = new Motion(this, 140);
        Text = text;
        BackColor = back;
        Font = primary ? Theme.Semibold(9.5f) : Theme.Ui(9.5f);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Cursor = Cursors.Hand;
        Margin = new Padding(0, 0, this.S(8), 0);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var text = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix);
        return new Size(Math.Max(this.S(92), text.Width + this.S(26)), this.S(34));
    }

    protected override void OnMouseEnter(EventArgs e) { _hover.To(1); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover.To(0); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        Brushwork.Prepare(g);
        var fill = _primary ? _theme.Accent : _theme.Input;
        fill = Brushwork.Blend(fill, _theme.Dark ? Color.White : Color.Black, (_primary ? 0.12f : 0.07f) * _hover.Value);
        if (_down) fill = Brushwork.Blend(fill, Color.Black, 0.12f);
        if (!Enabled) fill = _theme.Input;
        var focus = Focused && ShowFocusCues;
        Brushwork.Box(g, ClientRectangle, this.Sf(8), fill, focus ? _theme.Text : _primary ? fill : _theme.CardBorder, focus ? this.Sf(2) : 1);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, !Enabled ? _theme.Muted : _primary ? _theme.AccentText : _theme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Children side by side, wrapping to more rows when they don't fit.</summary>
internal sealed class WrapRow : Panel, IFlexHeight
{
    public int Gap { get; set; } = 8;

    public WrapRow(Color back, params Control[] children)
    {
        BackColor = back;
        Controls.AddRange(children);
    }

    public int HeightFor(int width) => Arrange(width, apply: false);

    protected override void OnLayout(LayoutEventArgs e) => Arrange(Width, apply: true);

    private int Arrange(int width, bool apply)
    {
        int x = 0, y = 0, row = 0;
        foreach (Control c in Controls)
        {
            if (!c.Visible && apply) continue;
            var size = c.AutoSize ? c.GetPreferredSize(Size.Empty) : c.Size;
            if (x > 0 && x + size.Width > width)
            {
                x = 0;
                y += row + this.S(Gap);
                row = 0;
            }
            if (apply) c.SetBounds(x, y, size.Width, size.Height);
            x += size.Width + this.S(Gap);
            row = Math.Max(row, size.Height);
        }
        return y + row;
    }
}

/// <summary>
/// One option of a group (the RadioButtons of a <see cref="WrapRow"/>): a rounded button with an optional picture.
/// Arrow keys move between them, like any radio group.
/// </summary>
internal sealed class Choice : RadioButton
{
    private readonly Theme _theme;
    private readonly Action<Graphics, RectangleF>? _icon;
    private readonly Size _iconSize;
    private readonly bool _tab;
    private readonly Motion _hover;
    private readonly Motion _on;

    /// <param name="icon">Draws the picture in its rectangle.</param>
    /// <param name="iconSize">Logical size of the picture.</param>
    /// <param name="tab">Tab style: the chosen one is filled with the accent color.</param>
    public Choice(Theme theme, string text, bool selected, Color back, Action<Graphics, RectangleF>? icon = null, Size iconSize = default, bool tab = false)
    {
        _theme = theme;
        _icon = icon;
        _iconSize = iconSize;
        _tab = tab;
        _hover = new Motion(this, 140);
        _on = new Motion(this, 200, selected ? 1 : 0);
        Text = text;
        BackColor = back;
        Font = Theme.Ui(9.5f);
        AutoSize = true;
        Cursor = Cursors.Hand;
        Checked = selected;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var text = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix);
        var icon = _icon is null ? 0 : this.S(_iconSize.Width) + this.S(8);
        return new Size(text.Width + icon + this.S(_tab ? 28 : 24), this.S(_tab ? 34 : 40));
    }

    protected override void OnMouseEnter(EventArgs e) { _hover.To(1); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover.To(0); base.OnMouseLeave(e); }

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        _on.To(Checked ? 1 : 0);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        Brushwork.Prepare(g);
        var on = _on.Value;
        var idle = Brushwork.Blend(_tab ? BackColor : _theme.Input, _theme.Selected, Enabled ? _hover.Value : 0);
        var fill = _tab ? Brushwork.Blend(idle, _theme.Accent, on) : idle;
        var focus = Focused && ShowFocusCues;
        var border = focus ? _theme.Text : _tab ? fill : Brushwork.Blend(_theme.CardBorder, _theme.Accent, on);
        Brushwork.Box(g, ClientRectangle, _tab ? Height / 2f : this.Sf(9), fill, border, focus ? this.Sf(2) : 1 + (this.Sf(2) - 1) * on);
        var left = this.S(_tab ? 14 : 12);
        if (_icon is not null)
        {
            float w = this.S(_iconSize.Width), h = this.S(_iconSize.Height);
            _icon(g, new RectangleF(left, (Height - h) / 2, w, h));
            left += (int)w + this.S(8);
        }
        var color = !Enabled ? _theme.Muted : _tab ? Brushwork.Blend(_theme.Text, _theme.AccentText, on) : _theme.Text;
        TextRenderer.DrawText(g, Text, Font, new Rectangle(left, 0, Width - left, Height), color,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
    }
}

/// <summary>A color of a group: a round swatch with a ring when chosen.</summary>
internal sealed class ColorDot : RadioButton
{
    private readonly Theme _theme;
    private readonly Color? _color;
    private readonly bool _more;
    private readonly Motion _on;

    /// <param name="color"><c>null</c> = automatic (half light, half dark).</param>
    /// <param name="more">The "choose any color" swatch: shows a plus sign.</param>
    public ColorDot(Theme theme, Color? color, string name, bool selected, Color back, bool more = false)
    {
        _theme = theme;
        _color = color;
        _more = more;
        _on = new Motion(this, 220, selected ? 1 : 0);
        BackColor = back;
        AccessibleName = name;
        AutoSize = false;
        Size = new Size(this.S(36), this.S(36));
        Cursor = Cursors.Hand;
        Checked = selected;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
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
        Brushwork.Prepare(g);
        var r = RectangleF.Inflate(ClientRectangle, -this.Sf(6), -this.Sf(6));
        using (var fill = new SolidBrush(_color ?? Color.FromArgb(0xF4, 0xF4, 0xF4))) g.FillEllipse(fill, r);
        if (_color is null && !_more)
            using (var half = new SolidBrush(Color.FromArgb(0x2A, 0x30, 0x3D)))
                g.FillPie(half, r.X, r.Y, r.Width, r.Height, -45, 180);
        using (var edge = new Pen(Color.FromArgb(90, _theme.Text))) g.DrawEllipse(edge, r);
        if (_more)
        {
            var dark = _color is { } c && Taskbar.WidgetRenderer.IsDark(c);
            using var plus = new Pen(dark ? Color.White : Color.FromArgb(0x24, 0x1F, 0x14), this.Sf(1.8f));
            float cx = Width / 2f, cy = Height / 2f, arm = this.Sf(5);
            g.DrawLine(plus, cx - arm, cy, cx + arm, cy);
            g.DrawLine(plus, cx, cy - arm, cx, cy + arm);
        }
        var on = Focused && ShowFocusCues ? 1 : _on.Value;
        if (on <= 0) return;
        // The ring grows out of the swatch.
        using var ring = new Pen(_on.Value > 0 ? _theme.Accent : _theme.Text, this.Sf(2.5f) * on);
        var inset = this.Sf(2 + 4 * (1 - on));
        g.DrawEllipse(ring, RectangleF.Inflate(ClientRectangle, -inset, -inset));
    }
}

/// <summary>Horizontal slider with its value written on the right.</summary>
internal sealed class Slider : Control
{
    private readonly Theme _theme;
    private readonly int _min;
    private readonly int _max;
    private readonly int _step;
    private readonly Func<int, string> _format;
    private int _value;
    private bool _dragging;

    public event Action<int>? Changed;

    public Slider(Theme theme, int min, int max, int step, int value, Func<int, string> format, int width, string name)
    {
        _theme = theme;
        (_min, _max, _step) = (min, max, step);
        _value = Math.Clamp(value, min, max);
        _format = format;
        BackColor = theme.Card;
        Size = new Size(this.S(width), this.S(34));
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.Slider;
        AccessibleName = name;
        AccessibleDescription = format(_value);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
    }

    private float Knob => this.Sf(9);
    private float TrackWidth => Width - this.Sf(58) - Knob * 2;

    private void Set(int value)
    {
        value = Math.Clamp(_min + (int)Math.Round((value - _min) / (double)_step) * _step, _min, _max);
        if (value == _value) return;
        _value = value;
        AccessibleDescription = _format(value);
        Invalidate();
        Changed?.Invoke(value);
    }

    private void FromMouse(int x) => Set(_min + (int)Math.Round(Math.Clamp((x - Knob) / TrackWidth, 0, 1) * (_max - _min)));

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        _dragging = true;
        FromMouse(e.X);
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (_dragging) FromMouse(e.X); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _dragging = false; }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override bool IsInputKey(Keys key) => key is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(key);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Left or Keys.Down) Set(_value - _step);
        else if (e.KeyCode is Keys.Right or Keys.Up) Set(_value + _step);
        else if (e.KeyCode == Keys.Home) Set(_min);
        else if (e.KeyCode == Keys.End) Set(_max);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        Brushwork.Prepare(g);
        var y = Height / 2f;
        var part = (_value - _min) / (float)Math.Max(1, _max - _min);
        var track = new RectangleF(Knob, y - this.Sf(2.5f), TrackWidth, this.Sf(5));
        using (var path = Px.Rounded(track, track.Height / 2))
        using (var brush = new SolidBrush(_theme.Track)) g.FillPath(brush, path);
        if (part > 0)
        {
            using var path = Px.Rounded(track with { Width = Math.Max(track.Height, track.Width * part) }, track.Height / 2);
            using var brush = new SolidBrush(_theme.Accent);
            g.FillPath(brush, path);
        }
        var x = track.X + track.Width * part;
        using (var knob = new SolidBrush(_theme.Accent)) g.FillEllipse(knob, x - Knob * 0.8f, y - Knob * 0.8f, Knob * 1.6f, Knob * 1.6f);
        using (var ring = new Pen(Focused && ShowFocusCues ? _theme.Text : _theme.Card, this.Sf(2)))
            g.DrawEllipse(ring, x - Knob * 0.8f, y - Knob * 0.8f, Knob * 1.6f, Knob * 1.6f);
        using var font = Theme.Ui(9.5f);
        TextRenderer.DrawText(g, _format(_value), font, new Rectangle(Width - this.S(54), 0, this.S(54), Height), _theme.Text,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

/// <summary>Drop-down list. Arrow keys change the value; Enter, Space or F4 open the list.</summary>
internal sealed class Dropdown : Control
{
    private readonly Theme _theme;
    private readonly string[] _items;
    private readonly Action<int> _onChange;
    private int _selected;
    private readonly Motion _hover;
    private long _closed;
    private ContextMenuStrip? _menu;

    public Dropdown(Theme theme, IEnumerable<string> items, int selected, int width, Action<int> onChange)
    {
        _theme = theme;
        _items = items.ToArray();
        _selected = Math.Clamp(selected, 0, Math.Max(0, _items.Length - 1));
        _onChange = onChange;
        _hover = new Motion(this, 140);
        BackColor = theme.Card;
        Font = Theme.Ui(9.5f);
        Size = new Size(this.S(width), this.S(34));
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.ComboBox;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
        UpdateName();
    }

    private void UpdateName() => AccessibleName = _items.Length > 0 ? _items[_selected] : "";

    private void Select(int index)
    {
        if (index < 0 || index >= _items.Length || index == _selected) return;
        _selected = index;
        UpdateName();
        Invalidate();
        _onChange(index);
    }

    private void Open()
    {
        // The click that closes the list must not open it again.
        if (Environment.TickCount64 - _closed < 150) return;
        var menu = new ContextMenuStrip { Font = Font, ShowImageMargin = false, ShowCheckMargin = true };
        MenuColors.Apply(menu, _theme);
        for (var i = 0; i < _items.Length; i++)
        {
            var index = i;
            var item = new ToolStripMenuItem(_items[i].Replace("&", "&&")) { Checked = i == _selected, ForeColor = _theme.Text, Padding = new Padding(0, this.S(4), 0, this.S(4)) };
            item.Click += (_, _) => Select(index);
            menu.Items.Add(item);
        }
        menu.MinimumSize = new Size(Width, 0);
        menu.Closed += (_, _) =>
        {
            _closed = Environment.TickCount64;
            // Already null when the page was rebuilt with the list open: Dispose takes care of the menu then.
            if (_menu != menu) return;
            _menu = null;
            BeginInvoke(menu.Dispose);
        };
        _menu = menu;
        menu.Show(this, new Point(0, Height + this.S(3)));
        if (_items.Length > 0) menu.Items[_selected].Select();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && _menu is { } menu)
        {
            _menu = null;
            menu.Close();
            menu.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover.To(1); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover.To(0); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override bool IsInputKey(Keys key) => key is Keys.Up or Keys.Down || base.IsInputKey(key);

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        Open();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Down && !e.Alt) Select(_selected + 1);
        else if (e.KeyCode == Keys.Up) Select(_selected - 1);
        else if (e.KeyCode is Keys.Enter or Keys.Space or Keys.F4 or Keys.Down) Open();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        Brushwork.Prepare(g);
        var focus = Focused && ShowFocusCues;
        Brushwork.Box(g, ClientRectangle, this.Sf(8), Brushwork.Blend(_theme.Input, _theme.Selected, _hover.Value), focus ? _theme.Text : _theme.CardBorder, focus ? this.Sf(2) : 1);
        TextRenderer.DrawText(g, _items.Length > 0 ? _items[_selected] : "", Font, new Rectangle(this.S(12), 0, Width - this.S(42), Height), _theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        using var pen = new Pen(_theme.Muted, this.Sf(1.6f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float x = Width - this.Sf(18), y = Height / 2f, a = this.Sf(4);
        g.DrawLines(pen, [new PointF(x - a, y - a / 2), new PointF(x, y + a / 2), new PointF(x + a, y - a / 2)]);
    }
}

/// <summary>Menus (drop-down lists and the tray menu) with the colors of the palette.</summary>
internal sealed class MenuColors : ProfessionalColorTable
{
    private readonly Theme _theme;

    private MenuColors(Theme theme)
    {
        _theme = theme;
        UseSystemColors = false;
    }

    public static void Apply(ToolStrip menu, Theme theme)
    {
        menu.Renderer = new Renderer(theme);
        menu.BackColor = theme.Card;
        menu.ForeColor = theme.Text;
    }

    public override Color ToolStripDropDownBackground => _theme.Card;
    public override Color ImageMarginGradientBegin => _theme.Card;
    public override Color ImageMarginGradientMiddle => _theme.Card;
    public override Color ImageMarginGradientEnd => _theme.Card;
    public override Color MenuBorder => _theme.CardBorder;
    public override Color MenuItemBorder => _theme.Selected;
    public override Color MenuItemSelected => _theme.Selected;
    public override Color SeparatorDark => _theme.CardBorder;
    public override Color SeparatorLight => _theme.CardBorder;

    private sealed class Renderer : ToolStripProfessionalRenderer
    {
        private readonly Theme _theme;

        public Renderer(Theme theme) : base(new MenuColors(theme))
        {
            _theme = theme;
            RoundedEdges = false;
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = e.ImageRectangle;
            using var pen = new Pen(_theme.Accent, Math.Max(1.6f, r.Height / 9f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            e.Graphics.DrawLines(pen,
            [
                new PointF(r.X + r.Width * 0.22f, r.Y + r.Height * 0.52f), new PointF(r.X + r.Width * 0.42f, r.Y + r.Height * 0.72f),
                new PointF(r.X + r.Width * 0.78f, r.Y + r.Height * 0.30f),
            ]);
        }
    }
}
