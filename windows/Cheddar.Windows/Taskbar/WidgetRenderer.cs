using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using Cheddar.Core.Display;

namespace Cheddar.Windows.Taskbar;

/// <summary>What is drawn before the number. Stored in settings.json as a number.</summary>
public enum WidgetStyle { Cheese = 0, Mouse = 1, Battery = 2, Ring = 3, NumberOnly = 4 }

/// <summary>
/// What is drawn behind the widget. Stored in settings.json as a number. By default the widget has its own color,
/// so it looks the same on any taskbar; only <see cref="None"/> adapts to the taskbar's color.
/// </summary>
public enum WidgetBackground { Solid = 0, Translucent = 1, None = 2 }

/// <summary>Appearance chosen in the Widget section.</summary>
/// <param name="Ink">Text color; <c>null</c> = automatic (light or dark, whichever reads better on the background).</param>
/// <param name="ColorByLevel">Paint the number green, orange or red by level (low battery is always red).</param>
/// <param name="Back">Background color.</param>
/// <param name="Size">Scale of the text and icon (1 = normal).</param>
internal readonly record struct WidgetLook(Color? Ink, bool ColorByLevel, WidgetStyle Style, bool ShowNumber, WidgetBackground Background, Color Back, float Size);

/// <summary>The reading; <c>Percent = null</c> = no reading yet.</summary>
internal readonly record struct WidgetContent(int? Percent, bool Charging, bool Stale, int Threshold, WidgetLook Look);

/// <summary>Draws the widget: on the taskbar, floating, and in the preview of the Widget section.</summary>
internal static class WidgetRenderer
{
    private const string FontFamily = "Segoe UI Semibold";

    /// <summary>Default background: the slate blue of Cheddar's icon.</summary>
    public static readonly Color DefaultBack = Color.FromArgb(0x34, 0x3B, 0x4A);

    /// <summary>Perceived brightness below the middle: light text reads better on it.</summary>
    public static bool IsDark(Color c) => 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B < 140;

    private readonly record struct Metrics(float FontPx, float Icon, float Bolt, float Pad, float Gap)
    {
        public Metrics Times(float k) => new(FontPx * k, Icon * k, Bolt * k, Pad, Gap * k);
    }

    /// <param name="thickness">Height of the taskbar (or of the floating widget's reference bar) in physical pixels.</param>
    private static Metrics For(float thickness, float scale, float size)
    {
        size = Math.Clamp(size, 0.7f, 1.5f);
        return new(FontPx: Math.Min(thickness * 0.32f, 15 * scale) * size, Icon: Math.Min(thickness * 0.46f, 22 * scale) * size,
            Bolt: Math.Min(thickness * 0.3f, 14 * scale) * size, Pad: 9 * scale, Gap: 5 * scale);
    }

    private static string Label(WidgetContent c) => c.Percent is { } p ? $"{p} %" : "--";

    /// <summary>The number can only be hidden when there is an icon to show the level.</summary>
    private static bool HasNumber(WidgetLook look) => look.ShowNumber || look.Style == WidgetStyle.NumberOnly;

    /// <summary>Width of an icon for its height.</summary>
    public static float IconWidth(WidgetStyle style, float height) => style switch
    {
        WidgetStyle.Cheese => height * 0.8f,
        WidgetStyle.Mouse => height * 0.68f,
        WidgetStyle.Battery => height * 1.2f,
        WidgetStyle.Ring => height * 0.92f,
        _ => 0,
    };

    private static Font NumberFont(Metrics m) => new(FontFamily, m.FontPx, FontStyle.Regular, GraphicsUnit.Pixel);

    private static int NumberWidth(WidgetContent c, Font font) =>
        TextRenderer.MeasureText(Label(c), font, Size.Empty, TextFormatFlags.NoPadding).Width;

    private static float ContentWidth(WidgetContent c, Metrics m)
    {
        var width = IconWidth(c.Look.Style, m.Icon);
        if (HasNumber(c.Look))
        {
            using var font = NumberFont(m);
            width += (width > 0 ? m.Gap : 0) + NumberWidth(c, font);
        }
        if (c.Charging) width += m.Gap / 2 + m.Bolt * 0.6f;
        return width;
    }

    /// <summary>Size on a taskbar: as thick as the bar and as long as the content.</summary>
    public static Size OnTaskbar(WidgetContent c, Size bar, bool horizontal, float scale)
    {
        if (!horizontal) return new Size(bar.Width, (int)Math.Round(40 * scale * Math.Clamp(c.Look.Size, 1f, 1.5f)));
        var m = For(bar.Height, scale, c.Look.Size);
        return new Size((int)Math.Ceiling(m.Pad * 2 + ContentWidth(c, m)), bar.Height);
    }

    public static Size Floating(WidgetContent c, float scale)
    {
        var m = For(48 * scale, scale, c.Look.Size);
        return new Size((int)Math.Ceiling(m.Pad * 2.6f + ContentWidth(c, m)), (int)Math.Ceiling(m.Icon + 16 * scale));
    }

    public static Bitmap Render(Size size, WidgetContent c, bool barDark, float scale, float hover, bool floating, bool horizontal = true)
    {
        var bitmap = new Bitmap(Math.Max(1, size.Width), Math.Max(1, size.Height), PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bitmap);
        Draw(g, new Rectangle(Point.Empty, size), c, barDark, scale, hover, floating, horizontal);
        return bitmap;
    }

    /// <param name="barDark">The taskbar is dark: only matters without a background.</param>
    /// <param name="floating">Over the desktop: always with a background, so it reads on any wallpaper.</param>
    /// <param name="horizontal">Direction of the taskbar. The widget's shape doesn't tell: with only the icon it is taller than wide.</param>
    public static void Draw(Graphics g, Rectangle bounds, WidgetContent c, bool barDark, float scale, float hover, bool floating, bool horizontal = true)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        // Floating without a background would be unreadable over some wallpapers: it keeps its color then.
        var bare = c.Look.Background == WidgetBackground.None && !floating;
        var dark = bare ? barDark : IsDark(c.Look.Back);
        var m = For(floating ? 48 * scale : horizontal ? bounds.Height : 40 * scale, scale, c.Look.Size);
        // A vertical taskbar sets the width (Windows 10): what doesn't fit is drawn smaller, not cut.
        if (!floating && !horizontal)
        {
            var room = Math.Max(1, bounds.Width - 8 * scale);
            var width = ContentWidth(c, m);
            if (width > room) m = m.Times(room / width);
        }

        // A nearly invisible background (alpha 1) so the whole widget takes clicks.
        using (var hit = new SolidBrush(Color.FromArgb(1, 0, 0, 0))) g.FillRectangle(hit, bounds);
        DrawBackground(g, bounds, c.Look, bare, dark, scale, hover, floating);

        var ink = c.Look.Ink ?? (dark ? Color.White : Color.FromArgb(0x1C, 0x1C, 0x1E));
        if (c.Stale) ink = Color.FromArgb(150, ink);
        var x = bounds.X + Math.Max(0, (bounds.Width - ContentWidth(c, m)) / 2);
        var mid = bounds.Y + bounds.Height / 2f;

        var iconWidth = IconWidth(c.Look.Style, m.Icon);
        if (iconWidth > 0)
        {
            DrawIcon(g, c.Look.Style, new RectangleF(x, mid - m.Icon / 2, iconWidth, m.Icon), c.Percent, c.Threshold, ink, c.Stale, dark);
            x += iconWidth + m.Gap;
        }
        if (HasNumber(c.Look))
        {
            var color = c.Percent is { } p && (c.Look.ColorByLevel || p <= c.Threshold)
                ? TrayIconRenderer.LevelColor(TaskbarLogic.Band(p, c.Threshold), dark) : ink;
            if (c.Stale) color = Color.FromArgb(150, color);
            using var font = NumberFont(m);
            var width = NumberWidth(c, font);
            using var brush = new SolidBrush(color);
            using var format = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center };
            format.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
            g.DrawString(Label(c), font, brush, new RectangleF(x, bounds.Y, width + 4, bounds.Height), format);
            x += width + m.Gap;
        }
        if (c.Charging) DrawBolt(g, x - m.Gap / 2, mid, m.Bolt, TrayIconRenderer.LevelColor(BatteryBand.High, dark));
    }

    private static void DrawBackground(Graphics g, Rectangle bounds, WidgetLook look, bool bare, bool dark, float scale, float hover, bool floating)
    {
        var inset = floating ? 0.5f : 5 * scale;
        var r = new RectangleF(bounds.X + (floating ? 0.5f : scale), bounds.Y + inset, bounds.Width - (floating ? 1 : 2 * scale), bounds.Height - inset * 2);
        if (r.Width <= 0 || r.Height <= 0) return;
        using var path = Rounded(r, floating ? r.Height / 2 : 8 * scale);
        var contrast = dark ? Color.White : Color.Black;
        if (!bare)
        {
            using var brush = new SolidBrush(look.Background == WidgetBackground.Translucent ? Color.FromArgb(175, look.Back) : look.Back);
            g.FillPath(brush, path);
            using var pen = new Pen(Color.FromArgb(38, contrast), Math.Max(1, scale));
            g.DrawPath(pen, path);
        }
        if (hover <= 0) return;
        using var highlight = new SolidBrush(Color.FromArgb((int)((dark ? 28 : 20) * hover), contrast));
        g.FillPath(highlight, path);
    }

    /// <summary>The icon alone (also used by the style buttons of the Widget section).</summary>
    public static void DrawIcon(Graphics g, WidgetStyle style, RectangleF r, int? percent, int threshold, Color ink, bool stale, bool dark)
    {
        var level = percent is { } p ? TrayIconRenderer.LevelColor(TaskbarLogic.Band(p, threshold), dark) : ink;
        if (stale) level = Color.FromArgb(150, level);
        var value = Math.Clamp(percent ?? 0, 0, 100) / 100f;
        switch (style)
        {
            case WidgetStyle.Cheese:
                DrawCheese(g, r, percent, threshold, stale);
                break;
            case WidgetStyle.Mouse:
                DrawMouse(g, r, percent, level, ink);
                break;
            case WidgetStyle.Battery:
            {
                var h = r.Width * 0.52f;
                var stroke = Math.Max(1.2f, h * 0.12f);
                var body = new RectangleF(r.X + stroke / 2, r.Y + (r.Height - h) / 2 + stroke / 2, r.Width * 0.89f - stroke, h - stroke);
                using (var path = Rounded(body, h * 0.28f))
                using (var pen = new Pen(ink, stroke)) g.DrawPath(pen, path);
                using (var tip = Rounded(new RectangleF(r.X + r.Width * 0.92f, r.Y + (r.Height - h * 0.36f) / 2, r.Width * 0.08f, h * 0.36f), h * 0.1f))
                using (var brush = new SolidBrush(ink)) g.FillPath(brush, tip);
                if (percent is null) break;
                var inner = RectangleF.Inflate(body, -stroke * 1.5f, -stroke * 1.5f);
                using (var fill = Rounded(new RectangleF(inner.X, inner.Y, Math.Max(stroke * 1.5f, inner.Width * value), inner.Height), h * 0.12f))
                using (var brush = new SolidBrush(level)) g.FillPath(brush, fill);
                break;
            }
            case WidgetStyle.Ring:
            {
                var stroke = r.Width * 0.17f;
                var circle = new RectangleF(r.X + stroke / 2, r.Y + (r.Height - r.Width) / 2 + stroke / 2, r.Width - stroke, r.Width - stroke);
                using (var track = new Pen(Color.FromArgb(70, ink), stroke)) g.DrawEllipse(track, circle);
                if (percent is null) break;
                using var arc = new Pen(level, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                if (value >= 1) g.DrawEllipse(arc, circle);
                else g.DrawArc(arc, circle, -90, Math.Max(1, 360 * value));
                break;
            }
        }
    }

    /// <summary>Cheddar's mouse, with the cheese at the battery's level (empty without a reading).</summary>
    /// <param name="level">Cheese to draw, 0…1, while it is filling; <c>null</c> = the percentage.</param>
    public static void DrawCheese(Graphics g, RectangleF r, int? percent, int threshold, bool stale, float? level = null)
    {
        // The drawing is square and leaves a margin at the sides: let it use the whole height.
        var side = r.Height * 1.12f;
        UI.CheddarArt.Draw(g, new RectangleF(r.X + (r.Width - side) / 2, r.Y + (r.Height - side) / 2, side, side),
            level ?? Math.Clamp(percent ?? 0, 0, 100) / 100f, _ => 1f, percent <= threshold, stale);
    }

    /// <summary>A plain outlined mouse that fills with <paramref name="fill"/>.</summary>
    public static void DrawMouse(Graphics g, RectangleF r, int? percent, Color fill, Color ink)
    {
        var stroke = Math.Max(1.2f, r.Height * 0.072f);
        var body = RectangleF.Inflate(r, -stroke / 2, -stroke / 2);
        using (var outline = Rounded(body, body.Width / 2))
        using (var pen = new Pen(ink, stroke)) g.DrawPath(pen, outline);

        var inner = RectangleF.Inflate(body, -stroke * 1.35f, -stroke * 1.35f);
        if (percent is { } p && inner is { Width: > 0, Height: > 0 })
        {
            // Full leaves the wheel uncovered.
            var height = Math.Max(stroke, inner.Height * 0.68f * Math.Clamp(p, 0, 100) / 100f);
            var state = g.Save();
            using (var clip = Rounded(inner, inner.Width / 2)) g.SetClip(clip, CombineMode.Intersect);
            using (var brush = new SolidBrush(fill)) g.FillRectangle(brush, inner.X, inner.Bottom - height, inner.Width, height);
            g.Restore(state);
        }
        using var wheel = Rounded(new RectangleF(r.X + r.Width / 2 - stroke / 2, r.Y + r.Height * 0.17f, stroke, r.Height * 0.15f), stroke / 2);
        using var wheelBrush = new SolidBrush(ink);
        g.FillPath(wheelBrush, wheel);
    }

    private static void DrawBolt(Graphics g, float x, float mid, float h, Color color)
    {
        var w = h * 0.6f;
        var top = mid - h / 2;
        PointF[] bolt =
        [
            new(x + w * 0.62f, top), new(x, top + h * 0.56f), new(x + w * 0.45f, top + h * 0.56f),
            new(x + w * 0.35f, top + h), new(x + w, top + h * 0.42f), new(x + w * 0.55f, top + h * 0.42f),
        ];
        using var brush = new SolidBrush(color);
        g.FillPolygon(brush, bolt);
    }

    private static GraphicsPath Rounded(RectangleF r, float radius) => UI.Px.Rounded(r, radius);
}
