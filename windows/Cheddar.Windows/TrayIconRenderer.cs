using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Cheddar.Core.Display;

namespace Cheddar.Windows;

/// <summary>
/// Draws the battery for the tray icon: big bold digits or Cheddar's mouse with its cheese. Digits are drawn as
/// filled outlines scaled to the pixel size, so they stay sharp on transparent backgrounds at any DPI.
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

    /// <param name="percent"><c>null</c> = no reading.</param>
    /// <param name="showNumber">Draw the percentage instead of the mouse silhouette.</param>
    /// <param name="stale">Dims the icon (mouse asleep).</param>
    public static Icon Render(int? percent, int threshold, bool showNumber, bool stale, int size)
    {
        using var bitmap = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            Prepare(g);
            // 100 would have to be squeezed to fit: the full mouse says the same.
            if (showNumber && percent is { } p && p < 100)
            {
                // Digits on a cheese tile (red when low): readable on any taskbar.
                var low = p <= threshold;
                var alpha = stale ? 170 : 255;
                using (var tile = new GraphicsPath())
                {
                    var d = size * 0.5f;
                    tile.AddArc(0, 0, d, d, 180, 90);
                    tile.AddArc(size - d, 0, d, d, 270, 90);
                    tile.AddArc(size - d, size - d, d, d, 0, 90);
                    tile.AddArc(0, size - d, d, d, 90, 90);
                    tile.CloseFigure();
                    using var fill = new SolidBrush(Color.FromArgb(alpha, low ? Color.FromArgb(0xD9, 0x3A, 0x2F) : Color.FromArgb(0xFF, 0xC0, 0x4A)));
                    g.FillPath(fill, tile);
                }
                FillDigits(g, TaskbarLogic.IconText(p), RectangleF.Inflate(new RectangleF(0, 0, size, size), -size * 0.09f, -size * 0.17f),
                    low ? Color.White : Color.FromArgb(0x24, 0x1F, 0x14));
            }
            else
            {
                UI.CheddarArt.Draw(g, new RectangleF(0, 0, size, size), Math.Clamp(percent ?? 0, 0, 100) / 100f, _ => 1f, percent <= threshold, stale);
            }
        }
        return ToIcon(bitmap);
    }

    /// <summary>Fills <paramref name="text"/> in bold, as big as the box allows without deforming it.</summary>
    private static void FillDigits(Graphics g, string text, RectangleF box, Color color)
    {
        if (box.Width <= 0 || box.Height <= 0) return;
        using var path = new GraphicsPath();
        using var family = new FontFamily("Segoe UI");
        path.AddString(text, family, (int)FontStyle.Bold, 100f, PointF.Empty, StringFormat.GenericTypographic);
        var bounds = path.GetBounds();
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        var scale = Math.Min(box.Height / bounds.Height, box.Width / bounds.Width);
        var x = box.X + (box.Width - bounds.Width * scale) / 2;
        var y = box.Y + (box.Height - bounds.Height * scale) / 2;
        using var matrix = new Matrix();
        matrix.Translate(x, y);
        matrix.Scale(scale, scale);
        matrix.Translate(-bounds.X, -bounds.Y);
        path.Transform(matrix);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    private static void Prepare(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Color.Transparent);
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

    private const int SM_CXSMICON = 49;

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);
}
