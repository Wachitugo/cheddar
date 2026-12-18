using System.Drawing.Drawing2D;
using Cheddar.Core.Display;
using Cheddar.Windows.Taskbar;

namespace Cheddar.Windows.UI;

/// <summary>Live preview: the widget at its real size and place on a sample desktop.</summary>
internal sealed class WidgetPreview : Control, IFlexHeight
{
    private readonly Func<(WidgetContent Content, WidgetSpot Spot, bool Visible)> _read;
    private readonly bool _centered = Shell.StartPositionAvailable();
    private readonly Theme _theme;
    private readonly bool _barDark = Shell.IsTaskbarDark();

    public WidgetPreview(Theme theme, Func<(WidgetContent, WidgetSpot, bool)> read)
    {
        _theme = theme;
        _read = read;
        BackColor = theme.Background;
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = L.T("Preview");
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    public int HeightFor(int width) => this.S(112);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        Brushwork.Prepare(g);
        using var frame = Px.Rounded(new RectangleF(0, 0, Width, Height), this.Sf(12));
        var saved = g.Save();
        g.SetClip(frame);

        var desk = new Rectangle(0, 0, Width, Height - this.S(48));
        var bar = new Rectangle(0, desk.Bottom, Width, Height - desk.Height);
        DesktopArt.Wallpaper(g, new Rectangle(0, 0, Width, Height), _theme);
        using (var fill = new SolidBrush(_barDark ? Color.FromArgb(0x20, 0x20, 0x20) : Color.FromArgb(0xEE, 0xEE, 0xEE))) g.FillRectangle(fill, bar);
        var ink = _barDark ? Color.White : Color.FromArgb(0x1C, 0x1C, 0x1E);

        // Sample app buttons and clock: what the widget has to leave free.
        var apps = new List<Rectangle>();
        var count = Width < this.S(560) ? 2 : DesktopArt.Apps.Length; // fewer, so the widget always fits
        var size = this.S(26);
        var pitch = this.S(40);
        var first = _centered ? (Width - count * pitch) / 2 : this.S(10);
        for (var i = 0; i < count; i++)
        {
            var slot = new Rectangle(first + i * pitch, bar.Y + (bar.Height - pitch) / 2, pitch, pitch);
            apps.Add(slot);
            using var app = Px.Rounded(new RectangleF(slot.X + (pitch - size) / 2f, slot.Y + (pitch - size) / 2f, size, size), this.Sf(6));
            using var color = new SolidBrush(DesktopArt.Apps[i]);
            g.FillPath(color, app);
        }
        var clock = new Rectangle(Width - this.S(84), bar.Y, this.S(84), bar.Height);
        using (var font = Theme.Ui(9f))
            TextRenderer.DrawText(g, DateTime.Now.ToString("t", System.Globalization.CultureInfo.CurrentCulture), font,
                clock with { Width = clock.Width - this.S(14) }, ink, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        var (content, spot, visible) = _read();
        if (visible)
        {
            var scale = DeviceDpi / 96f;
            var floating = WidgetPlacement.IsFloating(spot.Position);
            Rectangle? place = floating
                ? WidgetPlacement.Floating(desk, WidgetRenderer.Floating(content, scale), spot.Position, this.S(10), spot.X, spot.Y)
                : WidgetPlacement.OnTaskbar(TaskbarEdge.Bottom, bar, clock, apps, WidgetRenderer.OnTaskbar(content, bar.Size, true, scale),
                    TaskbarLogic.EffectivePosition(spot.Position, _centered), Rectangle.Empty, this.S(4), spot.X);
            if (place is { } bounds) WidgetRenderer.Draw(g, bounds, content, _barDark, scale, hover: 0, floating);
        }
        g.Restore(saved);
    }
}

/// <summary>The sample desktop of the preview and the position picker.</summary>
internal static class DesktopArt
{
    public static readonly Color[] Apps =
    [
        Color.FromArgb(0x6C, 0xA6, 0xE8), Color.FromArgb(0xF0, 0xC0, 0x62), Color.FromArgb(0x7C, 0xC4, 0x9A),
        Color.FromArgb(0xE5, 0x8F, 0x86), Color.FromArgb(0xA9, 0x97, 0xDD),
    ];

    /// <summary>Two soft hills in the tones of the palette, so it doesn't stand out from the page.</summary>
    public static void Wallpaper(Graphics g, Rectangle r, Theme theme)
    {
        var ink = theme.Dark ? Color.White : Color.Black;
        using var sky = new SolidBrush(Brushwork.Blend(theme.Input, ink, 0.03f));
        using var far = new SolidBrush(Brushwork.Blend(theme.Input, theme.Accent, 0.12f));
        using var near = new SolidBrush(Brushwork.Blend(theme.Input, theme.Accent, 0.22f));
        g.FillRectangle(sky, r);
        g.FillEllipse(far, r.X - r.Width * 0.1f, r.Y + r.Height * 0.42f, r.Width * 0.75f, r.Height * 1.2f);
        g.FillEllipse(near, r.X + r.Width * 0.38f, r.Y + r.Height * 0.5f, r.Width * 0.8f, r.Height * 1.2f);
    }
}

/// <summary>
/// A small screen where you click the place you want: the marked spots, or anywhere else for a free position.
/// Arrow keys go through the marked spots.
/// </summary>
internal sealed class PositionPicker : Control, IFlexHeight
{
    private readonly Theme _theme;
    private readonly bool _centered = Shell.StartPositionAvailable();
    private readonly Action<WidgetSpot> _onChange;
    private readonly ToolTip _tip = new() { InitialDelay = 250 };
    private WidgetSpot _spot;
    private WidgetPosition? _hover;
    private bool _pressed;

    public PositionPicker(Theme theme, WidgetSpot spot, Action<WidgetSpot> onChange)
    {
        _theme = theme;
        _spot = spot;
        _onChange = onChange;
        BackColor = theme.Card;
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.List;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        AccessibleName = NameOf(spot.Position);
    }

    public WidgetSpot Spot
    {
        get => _spot;
        set { _spot = value; AccessibleName = NameOf(value.Position); Invalidate(); }
    }

    public static string NameOf(WidgetPosition position) => L.T(position switch
    {
        WidgetPosition.StartOfTaskbar => "Start of the taskbar",
        WidgetPosition.NextToApps => "Next to your apps",
        WidgetPosition.FreeOnTaskbar => "Where you dropped it, on the taskbar",
        WidgetPosition.TopLeft => "Floating, top left",
        WidgetPosition.TopCenter => "Floating, top center",
        WidgetPosition.TopRight => "Floating, top right",
        WidgetPosition.BottomLeft => "Floating, bottom left",
        WidgetPosition.BottomCenter => "Floating, bottom center",
        WidgetPosition.BottomRight => "Floating, bottom right",
        WidgetPosition.FreeOnScreen => "Where you dropped it, on the screen",
        _ => "Next to the clock",
    });

    public int HeightFor(int width) => this.S(212);

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }

    // ---- Geometry ----

    private Rectangle Monitor
    {
        get
        {
            var width = Math.Min(Width - 2, this.S(372));
            return new Rectangle((Width - width) / 2, 1, width, Height - 2);
        }
    }

    private Rectangle Bar => Monitor with { Y = Monitor.Bottom - this.S(34), Height = this.S(34) };
    private Rectangle Desk => Monitor with { Height = Monitor.Height - this.S(34) };
    private Size Pill => new(this.S(38), this.S(20));

    private List<Rectangle> AppSlots()
    {
        var pitch = this.S(18);
        var first = _centered ? Bar.X + (Bar.Width - DesktopArt.Apps.Length * pitch) / 2 : Bar.X + this.S(8);
        return DesktopArt.Apps.Select((_, i) => new Rectangle(first + i * pitch, Bar.Y, pitch, Bar.Height)).ToList();
    }

    private Rectangle Clock => new(Bar.Right - this.S(44), Bar.Y, this.S(44), Bar.Height);

    private Rectangle? Place(WidgetPosition position, double x, double y) => WidgetPlacement.IsFloating(position)
        ? WidgetPlacement.Floating(Desk, Pill, position, this.S(10), x, y)
        : WidgetPlacement.OnTaskbar(TaskbarEdge.Bottom, Bar, Clock, AppSlots(), Pill, position, Rectangle.Empty, this.S(4), x);

    private IEnumerable<WidgetPosition> Spots => new[]
    {
        WidgetPosition.TopLeft, WidgetPosition.TopCenter, WidgetPosition.TopRight,
        WidgetPosition.BottomLeft, WidgetPosition.BottomCenter, WidgetPosition.BottomRight,
        WidgetPosition.StartOfTaskbar, WidgetPosition.NextToApps, WidgetPosition.NextToTray,
    }.Where(p => _centered || p != WidgetPosition.StartOfTaskbar);

    private WidgetPosition? HitTest(Point at)
    {
        foreach (var spot in Spots)
            if (Place(spot, 0, 0) is { } r && Rectangle.Inflate(r, this.S(5), this.S(5)).Contains(at)) return spot;
        return null;
    }

    // ---- Input ----

    private void Choose(WidgetSpot spot)
    {
        if (spot == _spot) return;
        Spot = spot;
        _onChange(spot);
    }

    private void FromMouse(Point at)
    {
        if (HitTest(at) is { } marked)
        {
            Choose(_spot with { Position = marked });
            return;
        }
        var onBar = at.Y >= Bar.Y;
        var area = onBar ? Bar : Desk;
        var (x, y) = WidgetPlacement.Fractions(area, new Rectangle(at.X - Pill.Width / 2, at.Y - Pill.Height / 2, Pill.Width, Pill.Height));
        Choose(_spot with { Position = onBar ? WidgetPosition.FreeOnTaskbar : WidgetPosition.FreeOnScreen, X = x, Y = onBar ? _spot.Y : y });
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button != MouseButtons.Left || !Monitor.Contains(e.Location)) return;
        _pressed = true;
        FromMouse(e.Location);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_pressed)
        {
            FromMouse(e.Location);
            return;
        }
        var hover = HitTest(e.Location);
        if (hover == _hover) return;
        _hover = hover;
        _tip.SetToolTip(this, hover is { } spot ? NameOf(spot) : null);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _pressed = false; }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = null; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override bool IsInputKey(Keys key) => key is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(key);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var step = e.KeyCode is Keys.Right or Keys.Down ? 1 : e.KeyCode is Keys.Left or Keys.Up ? -1 : 0;
        if (step == 0) return;
        var spots = Spots.ToList();
        var index = spots.IndexOf(_spot.Position);
        Choose(_spot with { Position = spots[index < 0 ? 0 : (index + step + spots.Count) % spots.Count] });
    }

    // ---- Drawing ----

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        Brushwork.Prepare(g);
        using var frame = Px.Rounded(Monitor, this.Sf(10));
        var saved = g.Save();
        g.SetClip(frame);
        DesktopArt.Wallpaper(g, Monitor, _theme);
        using (var bar = new SolidBrush(Color.FromArgb(0x24, 0x28, 0x32))) g.FillRectangle(bar, Bar);
        var slots = AppSlots();
        for (var i = 0; i < slots.Count; i++)
        {
            var s = this.S(13);
            using var app = Px.Rounded(new RectangleF(slots[i].X + (slots[i].Width - s) / 2f, slots[i].Y + (slots[i].Height - s) / 2f, s, s), this.Sf(3));
            using var brush = new SolidBrush(DesktopArt.Apps[i]);
            g.FillPath(brush, app);
        }
        using (var font = Theme.Ui(7.5f))
            TextRenderer.DrawText(g, DateTime.Now.ToString("t", System.Globalization.CultureInfo.InvariantCulture), font, Clock, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        foreach (var spot in Spots)
        {
            if (spot == _spot.Position || Place(spot, 0, 0) is not { } r) continue;
            using var path = Px.Rounded(r, r.Height / 2f);
            using var fill = new SolidBrush(Color.FromArgb(spot == _hover ? 120 : 40, spot is WidgetPosition.StartOfTaskbar or WidgetPosition.NextToApps or WidgetPosition.NextToTray ? Color.White : _theme.Text));
            g.FillPath(fill, path);
            using var edge = new Pen(spot is WidgetPosition.StartOfTaskbar or WidgetPosition.NextToApps or WidgetPosition.NextToTray ? Color.FromArgb(210, Color.White) : Color.FromArgb(170, _theme.Text), this.Sf(1.3f)) { DashStyle = DashStyle.Dash };
            g.DrawPath(edge, path);
        }
        if (Place(TaskbarLogic.EffectivePosition(_spot.Position, _centered), _spot.X, _spot.Y) is { } chosen)
        {
            using var path = Px.Rounded(chosen, chosen.Height / 2f);
            using var fill = new SolidBrush(_theme.Accent);
            g.FillPath(fill, path);
            using var edge = new Pen(_theme.AccentText, this.Sf(1.5f));
            g.DrawPath(edge, path);
            float h = this.S(13), w = WidgetRenderer.IconWidth(WidgetStyle.Mouse, h);
            WidgetRenderer.DrawMouse(g, new RectangleF(chosen.X + (chosen.Width - w) / 2, chosen.Y + (chosen.Height - h) / 2, w, h), 70,
                _theme.AccentText, _theme.AccentText);
        }
        g.Restore(saved);
        using var outline = new Pen(Focused && ShowFocusCues ? _theme.Text : _theme.CardBorder, this.Sf(Focused && ShowFocusCues ? 2 : 1));
        g.DrawPath(outline, frame);
    }
}
