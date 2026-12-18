// Regenerates Cheddar's Windows pictures after changing CheddarArt.cs:
//
//   dotnet run --project windows/tools/Artwork -- windows
//
// Cheddar.Windows/Assets/Cheddar.ico   icon of the app and the installer
// installer/art/side.png               left side of the installer
// installer/art/mouse-00…20.png        the mouse filling with cheese while it installs (5 % steps)
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Cheddar.Windows.UI;

if (args.Length != 1 || !Directory.Exists(Path.Combine(args[0], "installer")))
{
    Console.Error.WriteLine("Usage: dotnet run --project windows/tools/Artwork -- <path to the windows folder>");
    return 1;
}
var root = args[0];
File.WriteAllBytes(Path.Combine(root, "Cheddar.Windows", "Assets", "Cheddar.ico"), CheddarArt.Ico([16, 20, 24, 32, 40, 48, 64, 128, 256]));

var art = Directory.CreateDirectory(Path.Combine(root, "installer", "art")).FullName;

// Twice the size it has at 100 %, so it stays sharp on high-DPI screens.
using (var side = new Bitmap(440, 800, PixelFormat.Format24bppRgb))
{
    using var g = Graphics.FromImage(side);
    g.SmoothingMode = SmoothingMode.AntiAlias;
    using (var back = new LinearGradientBrush(new Rectangle(0, -1, side.Width, side.Height + 2), Color.FromArgb(0x40, 0x49, 0x5C), Color.FromArgb(0x23, 0x28, 0x33), 90f))
        g.FillRectangle(back, 0, 0, side.Width, side.Height);
    // Big, quiet cheese holes.
    using var hole = new SolidBrush(Color.FromArgb(16, 0xFF, 0xD7, 0x5E));
    foreach (var (x, y, r) in new[] { (40, 70, 120), (410, 190, 90), (70, 640, 80), (390, 730, 150), (250, 40, 34), (200, 735, 30) })
        g.FillEllipse(hole, x - r, y - r, r * 2, r * 2);
    side.Save(Path.Combine(art, "side.png"), ImageFormat.Png);
}

for (var step = 0; step <= 20; step++)
{
    using var mouse = CheddarArt.Render(320, step / 20f);
    mouse.Save(Path.Combine(art, $"mouse-{step:00}.png"), ImageFormat.Png);
}
Console.WriteLine($"Done: {art}");
return 0;
