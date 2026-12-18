using System.Runtime.InteropServices;

namespace Cheddar.Windows.UI;

/// <summary>
/// Colors and fonts of Cheddar's windows. Cheddar has its own palettes, picked in Preferences, and doesn't follow the
/// Windows light/dark mode. They avoid pure black and pure white so they are easy on the eyes.
/// </summary>
internal sealed class Theme
{
    /// <summary>English name: the settings value and the localization key.</summary>
    public required string Name { get; init; }
    public required bool Dark { get; init; }
    public required Color Background { get; init; }
    public required Color Sidebar { get; init; }
    public required Color Card { get; init; }
    public required Color CardBorder { get; init; }
    public required Color Input { get; init; }
    public required Color Text { get; init; }
    public required Color Muted { get; init; }
    public required Color Hover { get; init; }
    public required Color Selected { get; init; }
    public required Color Link { get; init; }
    public required Color Track { get; init; }
    public required Color Accent { get; init; }
    public Color AccentText => Color.FromArgb(0x24, 0x1F, 0x14);
    public required Color Good { get; init; }
    public required Color Warning { get; init; }
    public required Color Critical { get; init; }

    private static Color Hex(int rgb) => Color.FromArgb(255, Color.FromArgb(rgb));

    private static Theme Make(string name, bool dark, int background, int sidebar, int card, int border, int input, int text, int muted,
        int hover, int selected, int link, int track, int accent) => new()
    {
        Name = name,
        Dark = dark,
        Background = Hex(background),
        Sidebar = Hex(sidebar),
        Card = Hex(card),
        CardBorder = Hex(border),
        Input = Hex(input),
        Text = Hex(text),
        Muted = Hex(muted),
        Hover = Hex(hover),
        Selected = Hex(selected),
        Link = Hex(link),
        Track = Hex(track),
        Accent = Hex(accent),
        Good = Hex(dark ? 0x6FD08C : 0x2E9A4B),
        Warning = Hex(dark ? 0xF5B04C : 0xC77700),
        Critical = Hex(dark ? 0xFF7B72 : 0xC8372D),
    };

    /// <summary>The first one is the default: the slate blue of the icon with cheese accents.</summary>
    public static readonly Theme[] Palettes =
    [
        Make("Slate", true, 0x2A303D, 0x232833, 0x343B4A, 0x434B5D, 0x3E4657, 0xEDEFF5, 0xB4BBCB, 0x3B4354, 0x4A546A, 0x9CC7FF, 0x4C556A, 0xFFC04A),
        Make("Grape", true, 0x322B3D, 0x2A2434, 0x3E364B, 0x4F455E, 0x493F58, 0xF1ECF7, 0xC1B6CF, 0x453C54, 0x574C6A, 0xD2BCFF, 0x5A4F6C, 0xD9B8F5),
        Make("Forest", true, 0x27352F, 0x202C27, 0x32423B, 0x42554C, 0x3B4D45, 0xEAF3EE, 0xB0C3BA, 0x394B43, 0x475D53, 0x9EDFC0, 0x495E54, 0xFFC970),
        Make("Butter", false, 0xF6EDD6, 0xEEDFBC, 0xFFFAEC, 0xE3D4AE, 0xFFFDF5, 0x3B3222, 0x706244, 0xE8D7AE, 0xDFCA97, 0x85560A, 0xE6D9B8, 0xF5B335),
        Make("Sky", false, 0xE6EDF4, 0xD8E2EC, 0xF6F9FC, 0xCAD6E2, 0xFCFDFE, 0x27323F, 0x566474, 0xCDD9E5, 0xBFCFDE, 0x1F6199, 0xD0DBE6, 0x8DBFE8),
    ];

    private static Theme _current = Palettes[0];
    public static Theme Current() => _current;

    /// <summary>Applies the palette chosen in the settings (unknown or empty = the default one).</summary>
    public static void Use(string? name) => _current = Palettes.FirstOrDefault(p => p.Name == name) ?? Palettes[0];

    /// <summary>Progress color for a battery level, like the macOS menu.</summary>
    public Color BatteryColor(int percent, int threshold, bool charging) =>
        charging ? Good : percent <= threshold ? Critical : percent <= Math.Max(30, threshold * 2) ? Warning : Good;

    // ---- Fonts ----

    private static string? _uiFamily;
    private static string? _iconFamily;

    /// <summary>Segoe UI Variable (Windows 11) or Segoe UI (Windows 10).</summary>
    public static string UiFamily => _uiFamily ??= Installed("Segoe UI Variable Text") ?? "Segoe UI";
    private static string? _semiboldFamily;
    public static string UiSemibold => _semiboldFamily ??= Installed("Segoe UI Variable Display Semib") ?? "Segoe UI Semibold";
    /// <summary>Segoe Fluent Icons (Windows 11) or Segoe MDL2 Assets (Windows 10).</summary>
    public static string IconFamily => _iconFamily ??= Installed("Segoe Fluent Icons") ?? "Segoe MDL2 Assets";

    private static string? Installed(string family)
    {
        try
        {
            using var font = new Font(family, 10f);
            return string.Equals(font.Name, family, StringComparison.OrdinalIgnoreCase) ? family : null;
        }
        catch
        {
            return null;
        }
    }

    public static Font Ui(float size, FontStyle style = FontStyle.Regular) => new(UiFamily, size, style);
    public static Font Semibold(float size) => new(UiSemibold, size);
    public static Font Icons(float size) => new(IconFamily, size);

    // Segoe MDL2 / Fluent glyphs (same code points in both fonts).
    public const string GlyphKeyboard = "\uE765";
    public const string GlyphDevice = "\uE772";
    public const string GlyphMouse = "";
    public const string GlyphWidget = "\uE7F4";
    public const string GlyphTools = "";
    public const string GlyphSliders = "";
    public const string GlyphSettings = "";
    public const string GlyphInfo = "";
    public const string GlyphRefresh = "";
    public const string GlyphLock = "";
    public const string GlyphRuler = "";
    public const string GlyphSpeed = "";
    public const string GlyphCharging = "";
    public const string GlyphHeart = "";
    public const string GlyphGift = "";
}

/// <summary>Desktop Window Manager tweaks: the title bar uses the palette of the window.</summary>
internal static class Dwm
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE_OLD = 19;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    // Windows 11 (build 22000+).
    private const int DWMWA_BORDER_COLOR = 34;
    private const int DWMWA_CAPTION_COLOR = 35;
    private const int DWMWA_TEXT_COLOR = 36;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static void Apply(IntPtr hwnd, Theme theme)
    {
        try
        {
            var value = theme.Dark ? 1 : 0;
            if (DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref value, sizeof(int)) != 0)
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, ref value, sizeof(int));
            if (Environment.OSVersion.Version.Build >= 22000)
            {
                foreach (var (attribute, color) in new[]
                         {
                             (DWMWA_CAPTION_COLOR, theme.Sidebar), (DWMWA_TEXT_COLOR, theme.Text), (DWMWA_BORDER_COLOR, theme.CardBorder),
                         })
                {
                    var colorRef = ColorTranslator.ToWin32(color);
                    DwmSetWindowAttribute(hwnd, attribute, ref colorRef, sizeof(int));
                }
            }
        }
        catch
        {
            // Older Windows without these attributes: keep the default title bar.
        }
    }
}
