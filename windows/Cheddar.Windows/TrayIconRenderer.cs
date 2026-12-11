using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace Cheddar.Windows;

/// <summary>Dibuja el ícono de la bandeja: un mouse que se llena según la batería, o el número.</summary>
public static class TrayIconRenderer
{
    public static Color LevelColor(int percent, int threshold) =>
        percent <= threshold ? Color.FromArgb(0xFF, 0x3B, 0x30)
        : percent <= threshold * 2 ? Color.FromArgb(0xFF, 0x9F, 0x0A)
        : Color.FromArgb(0x34, 0xC7, 0x59);

    /// <param name="percent"><c>null</c> = sin lectura.</param>
    /// <param name="showNumber">Dibuja el porcentaje en vez de la silueta.</param>
    /// <param name="stale">Atenúa el ícono (mouse dormido).</param>
    public static Icon Render(int? percent, int threshold, bool showNumber, bool stale, bool darkTaskbar, int size)
    {
        using var bitmap = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);
            var ink = darkTaskbar ? Color.White : Color.FromArgb(0x1C, 0x1C, 0x1E);
            if (stale) ink = Color.FromArgb(150, ink);

            if (showNumber && percent is { } p)
            {
                var text = p >= 100 ? "99+" : p.ToString();
                var color = p <= threshold ? LevelColor(p, threshold) : ink;
                using var font = new Font("Segoe UI", size * (text.Length >= 3 ? 0.42f : 0.58f), FontStyle.Bold, GraphicsUnit.Pixel);
                using var brush = new SolidBrush(stale ? Color.FromArgb(150, color) : color);
                using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(text, font, brush, new RectangleF(-2, 0, size + 4, size), format);
            }
            else
            {
                DrawMouse(g, size, percent, threshold, ink, stale);
            }
        }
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

    private static void DrawMouse(Graphics g, int size, int? percent, int threshold, Color ink, bool stale)
    {
        var w = size * 0.56f;
        var h = size * 0.9f;
        var body = new RectangleF((size - w) / 2, (size - h) / 2, w, h);
        var stroke = Math.Max(1.2f, size / 14f);
        using var path = Rounded(body, w / 2);
        using (var pen = new Pen(ink, stroke)) g.DrawPath(pen, path);

        // Rueda.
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
        var color = LevelColor(p, threshold);
        using (var fill = new SolidBrush(stale ? Color.FromArgb(150, color) : color)) g.FillRectangle(fill, fillRect);
        g.Restore(state);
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

    /// <summary><c>true</c> si la barra de tareas usa tema oscuro (por defecto en Windows 10/11).</summary>
    public static bool IsTaskbarDark()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("SystemUsesLightTheme") is not int light || light == 0;
        }
        catch
        {
            return true;
        }
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);
}
