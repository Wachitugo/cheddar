using System.Text.Json;
using Microsoft.Win32;

namespace Cheddar.Windows;

/// <summary>Ajustes guardados en <c>%APPDATA%\Cheddar\settings.json</c>.</summary>
public sealed class AppSettings
{
    public int RefreshSeconds { get; set; } = 60;
    /// <summary>
    /// The tray icon shows the number instead of the mouse. A new name on purpose: the old <c>ShowPercentInIcon</c>
    /// was saved as <c>true</c> for everyone, and the widget already shows the number.
    /// </summary>
    public bool NumberInTrayIcon { get; set; }

    /// <summary>Show the battery as text on the taskbar, next to the tray (no hovering needed).</summary>
    public bool TaskbarBadge { get; set; } = true;
    /// <summary>Also on the taskbars of the other screens.</summary>
    public bool TaskbarBadgeAllScreens { get; set; } = true;
    /// <summary>Text color as <c>#RRGGBB</c>; empty = automatic (whichever reads better on the background).</summary>
    public string TaskbarBadgeColor { get; set; } = "";
    /// <summary>Paint the number green, orange or red by level.</summary>
    public bool TaskbarBadgeColorByLevel { get; set; }
    /// <summary>Icon before the number (<see cref="Taskbar.WidgetStyle"/>).</summary>
    public int WidgetStyle { get; set; }
    public bool WidgetShowNumber { get; set; } = true;
    /// <summary>What is drawn behind it (<see cref="Taskbar.WidgetBackground"/>).</summary>
    public int WidgetBackground { get; set; }
    /// <summary>Background color as <c>#RRGGBB</c>; empty = Cheddar's slate blue.</summary>
    public string WidgetBackColor { get; set; } = "";
    /// <summary>Last dragged position, 0…1 along the taskbar (X) or of the screen (X, Y).</summary>
    public double WidgetX { get; set; }
    public double WidgetY { get; set; }
    /// <summary>Screen where the floating widget was dropped (<c>\\.\DISPLAY2</c>); empty = the main one.</summary>
    public string WidgetScreen { get; set; } = "";
    /// <summary>The widget can't be dragged.</summary>
    public bool WidgetLocked { get; set; }
    /// <summary>Color palette of Cheddar's windows; it doesn't follow the Windows theme. Empty = the default one.</summary>
    public string Palette { get; set; } = "";
    /// <summary>Size in percent, 80…140.</summary>
    public int TaskbarBadgeSize { get; set; } = 100;
    public int LowBatteryThreshold { get; set; } = 15;
    /// <summary>Umbral de batería baja propio de algunos dispositivos (id → %); el resto usa <see cref="LowBatteryThreshold"/>.</summary>
    public Dictionary<string, int> LowBatteryThresholdOverrides { get; set; } = new();

    /// <summary>Umbral de un dispositivo: el suyo si lo tiene, si no el general.</summary>
    public int ThresholdFor(string? deviceId) =>
        deviceId is not null && LowBatteryThresholdOverrides.TryGetValue(deviceId, out var value) ? value : LowBatteryThreshold;
    public bool LowBatteryNotification { get; set; } = true;
    public bool IncludeExperimental { get; set; } = true;
    /// <summary>Mouse que se muestra en el ícono; vacío = automático.</summary>
    public string PrimaryMouseId { get; set; } = "";
    public bool CheckForUpdates { get; set; } = true;
    public DateTime? LastUpdateCheck { get; set; }
    public string SkippedVersion { get; set; } = "";
    public string NotifiedVersion { get; set; } = "";
    /// <summary>UI language ("en", "es", "pt-BR", "zh-Hans"); empty = follow Windows.</summary>
    public string Language { get; set; } = "";
    /// <summary>Closing the main window keeps Cheddar running in the tray (otherwise it exits).</summary>
    public bool CloseToTray { get; set; } = true;
    public bool ShowTrayIcon { get; set; } = true;
    /// <summary>The "Cheddar keeps running in the tray" notice was already shown once.</summary>
    public bool TrayHintShown { get; set; }
    public bool ShowSplash { get; set; } = true;
    /// <summary>0 = like Windows ("Show animations in Windows"), 1 = always, 2 = never.</summary>
    public int Animations { get; set; }
    /// <summary>Main window bounds in screen pixels ("x,y,width,height"); empty = centered.</summary>
    public string WindowBounds { get; set; } = "";
    public bool WindowMaximized { get; set; }
    /// <summary>Closing the main window minimizes it to the taskbar (its button keeps showing the battery).</summary>
    public bool CloseToTaskbar { get; set; }
    /// <summary>The cheese of the window's icon is the battery level.</summary>
    public bool ShowOnTaskbarButton { get; set; } = true;
    /// <summary>Where the widget goes (<see cref="Cheddar.Core.Display.WidgetPosition"/>).</summary>
    public int TaskbarWidgetPosition { get; set; }
    /// <summary>The user dismissed the "pin the tray icon" guide.</summary>
    public bool PinGuideDismissed { get; set; }
    /// <summary>The "pin the tray icon" notification was already shown once.</summary>
    public bool PinGuideNotified { get; set; }

    public static readonly int[] RefreshOptions = [30, 60, 120, 300];

    internal Taskbar.WidgetLook WidgetLook() => new(ParseColor(TaskbarBadgeColor), TaskbarBadgeColorByLevel,
        (Taskbar.WidgetStyle)Math.Clamp(WidgetStyle, 0, 4), WidgetShowNumber, (Taskbar.WidgetBackground)Math.Clamp(WidgetBackground, 0, 2),
        ParseColor(WidgetBackColor) ?? Taskbar.WidgetRenderer.DefaultBack, Math.Clamp(TaskbarBadgeSize, 80, 140) / 100f);

    internal Taskbar.WidgetSpot WidgetSpot() =>
        new(Cheddar.Core.Display.WidgetPlacement.Parse(TaskbarWidgetPosition), WidgetX, WidgetY, WidgetLocked, WidgetScreen ?? "");

    /// <summary>Back to the default look and place of the widget (it stays on or off).</summary>
    public void ResetWidget()
    {
        var defaults = new AppSettings();
        TaskbarBadgeAllScreens = defaults.TaskbarBadgeAllScreens;
        TaskbarBadgeColor = defaults.TaskbarBadgeColor;
        TaskbarBadgeColorByLevel = defaults.TaskbarBadgeColorByLevel;
        TaskbarBadgeSize = defaults.TaskbarBadgeSize;
        TaskbarWidgetPosition = defaults.TaskbarWidgetPosition;
        WidgetStyle = defaults.WidgetStyle;
        WidgetShowNumber = defaults.WidgetShowNumber;
        WidgetBackground = defaults.WidgetBackground;
        WidgetBackColor = defaults.WidgetBackColor;
        WidgetLocked = defaults.WidgetLocked;
        WidgetScreen = defaults.WidgetScreen;
    }

    /// <summary>A <c>#RRGGBB</c> setting, or <c>null</c> when empty or invalid.</summary>
    internal static System.Drawing.Color? ParseColor(string? value)
    {
        var hex = (value ?? "").Trim().TrimStart('#');
        return hex.Length == 6 && int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var rgb)
            ? System.Drawing.Color.FromArgb(255, System.Drawing.Color.FromArgb(rgb))
            : null;
    }

    private static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Cheddar");
    private static string FilePath => Path.Combine(Folder, "settings.json");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath)) return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch
        {
            // Archivo dañado: se usan los valores por defecto.
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
        }
        catch
        {
            // Sin permisos de escritura: se mantienen en memoria.
        }
    }
}

/// <summary>Inicio con Windows mediante <c>HKCU\Software\Microsoft\Windows\CurrentVersion\Run</c> (sin permisos de administrador).</summary>
public static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Cheddar";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string value && value.Contains(Environment.ProcessPath ?? "", StringComparison.OrdinalIgnoreCase);
        }
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled && Environment.ProcessPath is { } path) key.SetValue(ValueName, $"\"{path}\" {Program.BackgroundArgument}");
        else key.DeleteValue(ValueName, false);
    }
}
