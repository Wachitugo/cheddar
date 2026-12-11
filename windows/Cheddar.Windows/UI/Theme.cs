using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Cheddar.Windows.UI;

/// <summary>Colors and fonts of the main window. Follows the Windows app theme (light or dark).</summary>
internal sealed class Theme
{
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

    /// <summary>Cheddar's brand color (the macOS icon's cheese yellow).</summary>
    public static readonly Color Accent = Color.FromArgb(0xFF, 0xB0, 0x20);
    public static readonly Color AccentText = Color.FromArgb(0x1B, 0x1B, 0x1B);
    public static readonly Color Good = Color.FromArgb(0x2E, 0xA0, 0x43);
    public static readonly Color Warning = Color.FromArgb(0xE3, 0x9B, 0x00);
    public static readonly Color Critical = Color.FromArgb(0xD1, 0x34, 0x38);

    public static readonly Theme Light = new()
    {
        Dark = false,
        Background = Color.FromArgb(0xF3, 0xF3, 0xF3),
        Sidebar = Color.FromArgb(0xEB, 0xEB, 0xEB),
        Card = Color.White,
        CardBorder = Color.FromArgb(0xE3, 0xE3, 0xE3),
        Input = Color.White,
        Text = Color.FromArgb(0x1B, 0x1B, 0x1B),
        Muted = Color.FromArgb(0x5E, 0x5E, 0x5E),
        Hover = Color.FromArgb(0xE0, 0xE0, 0xE0),
        Selected = Color.FromArgb(0xDD, 0xDD, 0xDD),
        Link = Color.FromArgb(0x00, 0x5F, 0xB8),
        Track = Color.FromArgb(0xE6, 0xE6, 0xE6),
    };

    public static readonly Theme DarkTheme = new()
    {
        Dark = true,
        Background = Color.FromArgb(0x20, 0x20, 0x20),
        Sidebar = Color.FromArgb(0x1A, 0x1A, 0x1A),
        Card = Color.FromArgb(0x2B, 0x2B, 0x2B),
        CardBorder = Color.FromArgb(0x3A, 0x3A, 0x3A),
        Input = Color.FromArgb(0x37, 0x37, 0x37),
        Text = Color.FromArgb(0xF2, 0xF2, 0xF2),
        Muted = Color.FromArgb(0xA8, 0xA8, 0xA8),
        Hover = Color.FromArgb(0x2D, 0x2D, 0x2D),
        Selected = Color.FromArgb(0x33, 0x33, 0x33),
        Link = Color.FromArgb(0x60, 0xCD, 0xFF),
        Track = Color.FromArgb(0x45, 0x45, 0x45),
    };

    /// <summary><c>HKCU\…\Themes\Personalize\AppsUseLightTheme</c>: 0 = dark; missing = light.</summary>
    public static bool SystemUsesLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is not int value || value != 0;
        }
        catch
        {
            return true;
        }
    }

    public static Theme Current() => SystemUsesLightTheme() ? Light : DarkTheme;

    /// <summary>Progress color for a battery level, like the macOS menu.</summary>
    public static Color BatteryColor(int percent, int threshold, bool charging) =>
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
    public const string GlyphMouse = "";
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

/// <summary>Desktop Window Manager tweaks: dark title bar and the Windows 11 Mica backdrop.</summary>
internal static class Dwm
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE_OLD = 19;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
    private const int DWMSBT_MAINWINDOW = 2; // Mica

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string? appName, string? idList);

    public static void Apply(IntPtr hwnd, bool dark)
    {
        try
        {
            var value = dark ? 1 : 0;
            if (DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref value, sizeof(int)) != 0)
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, ref value, sizeof(int));
            if (Environment.OSVersion.Version.Build >= 22621)
            {
                var backdrop = DWMSBT_MAINWINDOW;
                DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
            }
        }
        catch
        {
            // Older Windows without these attributes: keep the default title bar.
        }
    }

    /// <summary>Dark scroll bars and combo box lists (the same theme File Explorer uses).</summary>
    public static void DarkControl(Control control, bool dark, string darkTheme = "DarkMode_Explorer")
    {
        void Set()
        {
            try { SetWindowTheme(control.Handle, dark ? darkTheme : "Explorer", null); }
            catch { /* uxtheme without dark mode */ }
        }
        if (control.IsHandleCreated) Set();
        else control.HandleCreated += (_, _) => Set();
    }
}
