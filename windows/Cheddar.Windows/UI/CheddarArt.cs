using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Cheddar.Windows.UI;

/// <summary>
/// Cheddar's icon on Windows: a tilted mouse made of cheese, without a tile behind it, so it still reads at 16 px on
/// a light or dark taskbar. Used by the windows, the splash and the taskbar button (where the cheese is the battery),
/// and by <c>windows/tools/Artwork</c>, which writes the .ico and the installer pictures from this same drawing.
/// </summary>
internal static class CheddarArt
{
    private static readonly Color CheeseLight = Color.FromArgb(0xFF, 0xD7, 0x5E);
    private static readonly Color CheeseDeep = Color.FromArgb(0xFF, 0xAE, 0x1F);
    private static readonly Color HoleColor = Color.FromArgb(0xE0, 0x86, 0x0C);
    private static readonly Color Shell = Color.FromArgb(0x4A, 0x54, 0x69);
    private static readonly Color Edge = Color.FromArgb(0x24, 0x29, 0x35);
    private static readonly Color LowFill = Color.FromArgb(0xFF, 0x5B, 0x4F);

    /// <summary>Holes as (x, y, radius) in the icon's own units; the ones on the edge look bitten.</summary>
    public static readonly (float X, float Y, float R)[] Holes = [(-120, 130, 74), (112, 250, 92), (-40, 345, 44), (208, 60, 60), (-262, 300, 62)];

    private const float W = 560, H = 860, Tilt = 24;
    /// <summary>Half the height of the tilted mouse: where the cheese starts and ends.</summary>
    private const float Reach = 412;

    public static Bitmap Render(int size, float fill = 1f, bool low = false, bool dim = false)
    {
        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bitmap);
        g.Clear(Color.Transparent);
        Draw(g, new RectangleF(0, 0, size, size), fill, _ => 1f, low, dim);
        return bitmap;
    }

    /// <param name="bounds">Square area of the icon.</param>
    /// <param name="fill">Cheese level 0…1.</param>
    /// <param name="holeScale">Scale 0…1 (may overshoot) of each hole, for the splash.</param>
    /// <param name="low">Low battery: what is left is red, and at 0 % a sliver still shows (without a reading it is empty).</param>
    /// <param name="dim">Last known level of a sleeping mouse: duller cheese.</param>
    public static void Draw(Graphics g, RectangleF bounds, float fill, Func<int, float> holeScale, bool low = false, bool dim = false)
    {
        var saved = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        // Origin at the center, 1024 units wide, tilted.
        g.TranslateTransform(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        g.ScaleTransform(bounds.Width / 960f, bounds.Width / 960f);
        g.RotateTransform(Tilt);
        // Small icons: thicker lines and fewer holes, or they turn into noise.
        var small = bounds.Width <= 32;
        var edge = small ? 64f : 44f;

        Color Tone(Color c) => dim ? Color.FromArgb((c.R + Shell.R) / 2, (c.G + Shell.G) / 2, (c.B + Shell.B) / 2) : c;
        using var body = Body();
        using (var shell = new SolidBrush(Shell)) g.FillPath(shell, body);

        var inside = g.Save();
        g.SetClip(body, CombineMode.Intersect);
        if (fill > 0 || low)
        {
            // The level stays horizontal, like a liquid, although the mouse is tilted.
            // Never thinner than a sliver that can be seen.
            var top = fill >= 1 ? -1000 : Reach - 2 * Reach * Math.Max(fill, 0.2f);
            var level = g.Save();
            g.RotateTransform(-Tilt);
            g.SetClip(new RectangleF(-1000, top, 2000, 2000), CombineMode.Intersect);
            g.RotateTransform(Tilt);
            using (var cheese = low ? (Brush)new SolidBrush(Tone(LowFill)) : new LinearGradientBrush(new RectangleF(-W / 2, -H / 2 - 1, W, H + 2), Tone(CheeseLight), Tone(CheeseDeep), 90f))
                g.FillRectangle(cheese, -W, -H, W * 2, H * 2);
            if (!low)
            {
                using var hole = new SolidBrush(Tone(HoleColor));
                for (var i = 0; i < (small ? 2 : Holes.Length); i++)
                {
                    var r = Holes[i].R * holeScale(i) * (small ? 1.15f : 1f);
                    if (r > 0) g.FillEllipse(hole, Holes[i].X - r, Holes[i].Y - r, r * 2, r * 2);
                }
            }
            g.Restore(level);
        }
        // The two buttons.
        using (var seam = new Pen(Edge, edge * 0.6f))
        {
            g.DrawLine(seam, 0, -H / 2, 0, -60);
            g.DrawBezier(seam, -W / 2, -60, -W / 5, -20, W / 5, -20, W / 2, -60);
        }
        g.Restore(inside);

        using (var outline = new Pen(Edge, edge) { LineJoin = LineJoin.Round }) g.DrawPath(outline, body);
        var wheel = small ? 120f : 92f;
        using (var slot = Capsule(-wheel / 2, -330, wheel, 210))
        using (var brush = new SolidBrush(Edge)) g.FillPath(brush, slot);
        if (!small)
            using (var tire = Capsule(-18, -290, 36, 130))
            using (var brush = new SolidBrush(Color.FromArgb(0xFF, 0xF1, 0xCC))) g.FillPath(brush, tire);
        g.Restore(saved);
    }

    /// <summary>The drawing as an .ico with one sharp image per size.</summary>
    public static byte[] Ico(int[] sizes, float fill = 1f, bool low = false, bool dim = false)
    {
        var images = sizes.Select(size =>
        {
            using var bitmap = Render(size, fill, low, dim);
            using var png = new MemoryStream();
            bitmap.Save(png, ImageFormat.Png);
            return png.ToArray();
        }).ToList();
        using var ico = new MemoryStream();
        using var writer = new BinaryWriter(ico);
        writer.Write((short)0);
        writer.Write((short)1);
        writer.Write((short)sizes.Length);
        var offset = 6 + 16 * sizes.Length;
        for (var i = 0; i < sizes.Length; i++)
        {
            writer.Write((byte)sizes[i]); // 256 is written as 0.
            writer.Write((byte)sizes[i]);
            writer.Write((short)0);
            writer.Write((short)1);
            writer.Write((short)32);
            writer.Write(images[i].Length);
            writer.Write(offset);
            offset += images[i].Length;
        }
        foreach (var image in images) writer.Write(image);
        writer.Flush();
        return ico.ToArray();
    }

    /// <summary>Window icon with the cheese at the battery's level.</summary>
    public static Icon LevelIcon(int percent, bool low, bool dim)
    {
        using var ico = new MemoryStream(Ico([16, 20, 24, 32, 40, 48, 64], Math.Clamp(percent, 0, 100) / 100f, low, dim));
        return new Icon(ico, 32, 32);
    }

    /// <summary>Rounder at the front, wider at the palm.</summary>
    private static GraphicsPath Body()
    {
        const float x = W / 2, y = H / 2;
        var path = new GraphicsPath();
        path.AddBezier(0, -y, x * 0.80f, -y, x * 0.92f, -y * 0.62f, x * 0.94f, -y * 0.16f);
        path.AddBezier(x * 0.94f, -y * 0.16f, x * 1.10f, y * 0.52f, x * 0.84f, y, 0, y);
        path.AddBezier(0, y, -x * 0.84f, y, -x * 1.10f, y * 0.52f, -x * 0.94f, -y * 0.16f);
        path.AddBezier(-x * 0.94f, -y * 0.16f, -x * 0.92f, -y * 0.62f, -x * 0.80f, -y, 0, -y);
        path.CloseFigure();
        return path;
    }

    private static GraphicsPath Capsule(float x, float y, float w, float h)
    {
        var path = new GraphicsPath();
        path.AddArc(x, y, w, w, 180, 180);
        path.AddArc(x, y + h - w, w, w, 0, 180);
        path.CloseFigure();
        return path;
    }
}
