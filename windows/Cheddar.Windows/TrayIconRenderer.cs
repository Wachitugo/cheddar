using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Cheddar.Core.Display;

namespace Cheddar.Windows;

/// <summary>
/// Draws the battery for the tray icon (big bold digits or the filling mouse), the overlay badge of the
/// taskbar button and the experimental taskbar widget. Digits are drawn as filled outlines scaled to the
/// pixel size, so they stay sharp on transparent backgrounds at any DPI.
/// </summary>
public static class TrayIconRenderer
{
    /// <summary>Level color with enough contrast on the taskbar (dark or light).</summary>
    public static Color LevelColor(BatteryBand band, bool darkTaskbar) => band switch
    {
        BatteryBand.Low => darkTaskbar ? Color.FromArgb(0xFF, 0x45, 0x3A) : Color.FromArgb(0xC4, 0x2B, 0x1C),
        BatteryBand.Medium => darkTaskbar ? Color.FromArgb(0xFF, 0xB0, 0x20) : Color.FromArgb(0xA8, 0x5D, 0x00),
        BatteryBand.High => darkTaskbar ? Color.FromArgb(0x34, 0xC7, 0x59) : Color.FromArgb(0x1E, 0x8E, 0x3E),
        _ => darkTaskbar ? Color.FromArgb(0x9A, 0x9A, 0x9A) : Color.FromArgb(0x6E, 0x6E, 0x6E),
    };

    public static Color LevelColor(int percent, int threshold) => LevelColor(TaskbarLogic.Band(percent, threshold), darkTaskbar: true);

    /// <summary>Text color on the taskbar: white on dark, near-black on light.</summary>
    public static Color Ink(bool darkTaskbar) => darkTaskbar ? Color.White : Color.FromArgb(0x1C, 0x1C, 0x1E);

    /// <param name="percent"><c>null</c> = no reading.</param>
    /// <param name="showNumber">Draw the percentage instead of the mouse silhouette.</param>
    /// <param name="stale">Dims the icon (mouse asleep).</param>
    public static Icon Render(int? percent, int threshold, bool showNumber, bool stale, bool darkTaskbar, int size)
    {
        using var bitmap = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            Prepare(g);
            var ink = Ink(darkTaskbar);
            var alpha = stale ? 150 : 255;
            if (showNumber && percent is { } p)
            {
                var band = TaskbarLogic.Band(p, threshold);
                // Level bar along the bottom edge; the digits fill the rest of the icon.
                var bar = Math.Max(2, (int)Math.Round(size / 8f));
                var digits = band == BatteryBand.Low ? LevelColor(band, darkTaskbar) : ink;
                FillDigits(g, TaskbarLogic.IconText(p), new RectangleF(0, 0, size, size - bar - Math.Max(1, size / 16)), Color.FromArgb(alpha, digits));
                using var track = new SolidBrush(Color.FromArgb(stale ? 40 : 70, ink));
                g.FillRectangle(track, 0, size - bar, size, bar);
                using var fill = new SolidBrush(Color.FromArgb(alpha, LevelColor(band, darkTaskbar)));
                g.FillRectangle(fill, 0, size - bar, Math.Max(bar, size * Math.Clamp(p, 0, 100) / 100f), bar);
            }
            else
            {
                DrawMouse(g, size, percent, threshold, Color.FromArgb(alpha, ink), stale, darkTaskbar);
            }
        }
        return ToIcon(bitmap);
    }

    /// <summary>Overlay badge for the taskbar button: the percentage in white on a level-colored rounded square.</summary>
    public static Icon RenderBadge(int percent, int threshold, int size)
    {
        using var bitmap = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            Prepare(g);
            var band = TaskbarLogic.Band(percent, threshold);
            var back = LevelColor(band, darkTaskbar: false);
            using var path = Rounded(new RectangleF(0, 0, size - 0.5f, size - 0.5f), size / 4f);
            using (var brush = new SolidBrush(back)) g.FillPath(brush, path);
            var inset = Math.Max(1, size / 10f);
            FillDigits(g, TaskbarLogic.IconText(percent), RectangleF.Inflate(new RectangleF(0, 0, size, size), -inset, -inset * 1.4f), Color.White);
        }
        return ToIcon(bitmap);
    }

    /// <summary>
    /// Widget for the taskbar: a battery glyph and "82 %". Fully transparent pixels let clicks through,
    /// so the background is painted with alpha 1 to keep the whole widget clickable.
    /// </summary>
    public static Bitmap RenderWidget(Size size, int? percent, bool? charging, int threshold, bool darkTaskbar, bool horizontal)
    {
        var bitmap = new Bitmap(Math.Max(1, size.Width), Math.Max(1, size.Height), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bitmap);
        Prepare(g);
        using (var hit = new SolidBrush(Color.FromArgb(1, 0, 0, 0))) g.FillRectangle(hit, 0, 0, bitmap.Width, bitmap.Height);
        var ink = Ink(darkTaskbar);
        var band = TaskbarLogic.Band(percent, threshold);
        var level = charging == true ? (darkTaskbar ? Color.FromArgb(0x4C, 0xC2, 0xFF) : Color.FromArgb(0x00, 0x67, 0xC0)) : LevelColor(band, darkTaskbar);
        var text = percent is { } p ? TaskbarLogic.IconText(p) + " %" : "--";
        var w = bitmap.Width;
        var h = bitmap.Height;

        RectangleF battery, label;
        if (horizontal)
        {
            var bh = h * 0.42f;
            var bw = bh * 1.9f;
            battery = new RectangleF(h * 0.18f, (h - bh) / 2, bw, bh);
            label = new RectangleF(battery.Right + h * 0.2f, h * 0.2f, w - battery.Right - h * 0.3f, h * 0.6f);
        }
        else
        {
            var bw = w * 0.5f;
            var bh = bw * 0.52f;
            battery = new RectangleF((w - bw) / 2, h * 0.1f, bw, bh);
            label = new RectangleF(w * 0.08f, battery.Bottom + h * 0.1f, w * 0.84f, h - battery.Bottom - h * 0.18f);
        }
        DrawBattery(g, battery, percent, ink, level);
        FillDigits(g, text, label, percent is null ? Color.FromArgb(160, ink) : ink, alignLeft: horizontal);
        return bitmap;
    }

    private static void DrawBattery(Graphics g, RectangleF r, int? percent, Color ink, Color level)
    {
        var stroke = Math.Max(1f, r.Height / 8f);
        var nub = r.Width * 0.08f;
        var body = new RectangleF(r.X, r.Y, r.Width - nub, r.Height);
        using (var pen = new Pen(Color.FromArgb(220, ink), stroke))
        using (var path = Rounded(body, r.Height / 4f))
            g.DrawPath(pen, path);
        using (var brush = new SolidBrush(Color.FromArgb(220, ink)))
            g.FillRectangle(brush, body.Right, r.Y + r.Height * 0.32f, nub, r.Height * 0.36f);
        if (percent is not { } p) return;
        var inner = RectangleF.Inflate(body, -stroke * 1.5f, -stroke * 1.5f);
        var width = Math.Max(stroke, inner.Width * Math.Clamp(p, 0, 100) / 100f);
        using var fill = new SolidBrush(level);
        g.FillRectangle(fill, inner.X, inner.Y, width, inner.Height);
    }

    /// <summary>Fills <paramref name="text"/> in bold, scaled to the box: full height, squeezed horizontally when too wide.</summary>
    private static void FillDigits(Graphics g, string text, RectangleF box, Color color, bool alignLeft = false)
    {
        if (box.Width <= 0 || box.Height <= 0) return;
        using var path = new GraphicsPath();
        using var family = new FontFamily("Segoe UI");
        path.AddString(text, family, (int)FontStyle.Bold, 100f, PointF.Empty, StringFormat.GenericTypographic);
        var bounds = path.GetBounds();
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        var scaleY = box.Height / bounds.Height;
        var scaleX = Math.Min(scaleY, box.Width / bounds.Width);
        var width = bounds.Width * scaleX;
        var x = alignLeft ? box.X : box.X + (box.Width - width) / 2;
        using var matrix = new Matrix();
        matrix.Translate(x, box.Y);
        matrix.Scale(scaleX, scaleY);
        matrix.Translate(-bounds.X, -bounds.Y);
        path.Transform(matrix);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    private static void DrawMouse(Graphics g, int size, int? percent, int threshold, Color ink, bool stale, bool darkTaskbar)
    {
        var w = size * 0.56f;
        var h = size * 0.9f;
        var body = new RectangleF((size - w) / 2, (size - h) / 2, w, h);
        var stroke = Math.Max(1.2f, size / 14f);
        using var path = Rounded(body, w / 2);
        using (var pen = new Pen(ink, stroke)) g.DrawPath(pen, path);

        // Wheel.
        using (var wheel = new SolidBrush(ink))
            g.FillRectangle(wheel, body.X + w / 2 - stroke / 2, body.Y + h * 0.16f, stroke, h * 0.18f);

        if (percent is not { } p) return;
        var inset = stroke * 1.6f;
        var inner = RectangleF.Inflate(body, -inset, -inset);
        var fillHeight = Math.Max(stroke, inner.Height * 0.6f * p / 100f);
        var fillRect = new RectangleF(inner.X, inner.Bottom - fillHeight, inner.Width, fillHeight);
        using var clip = Rounded(inner, inner.Width / 2);
        var state = g.Save();
        g.SetClip(clip);
        var color = LevelColor(TaskbarLogic.Band(p, threshold), darkTaskbar);
        using (var fill = new SolidBrush(stale ? Color.FromArgb(150, color) : color)) g.FillRectangle(fill, fillRect);
        g.Restore(state);
    }

    private static void Prepare(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Color.Transparent);
    }

    private static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static Icon ToIcon(Bitmap bitmap)
    {
        var handle = bitmap.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(handle);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    /// <summary>Small icon size for the taskbar's DPI (the tray may be on a monitor with another scale).</summary>
    public static int TrayIconSize()
    {
        var dpi = Taskbar.Shell.PrimaryTaskbar()?.Dpi ?? 96;
        try
        {
            var size = GetSystemMetricsForDpi(SM_CXSMICON, (uint)dpi);
            if (size > 0) return size;
        }
        catch (EntryPointNotFoundException)
        {
            // Windows 10 before 1607.
        }
        return Math.Max(TaskbarLogic.IconSizeForDpi(dpi), SystemInformation.SmallIconSize.Width);
    }

    public static bool IsTaskbarDark() => Taskbar.Shell.IsTaskbarDark();

    private const int SM_CXSMICON = 49;

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);
}
