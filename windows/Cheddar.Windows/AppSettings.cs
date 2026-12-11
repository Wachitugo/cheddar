using System.Text.Json;
using Microsoft.Win32;

namespace Cheddar.Windows;

/// <summary>Ajustes guardados en <c>%APPDATA%\Cheddar\settings.json</c>.</summary>
public sealed class AppSettings
{
    public int RefreshSeconds { get; set; } = 60;
    public bool ShowPercentInIcon { get; set; } = true;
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
    /// <summary>Main window bounds in screen pixels ("x,y,width,height"); empty = centered.</summary>
    public string WindowBounds { get; set; } = "";
    public bool WindowMaximized { get; set; }
    /// <summary>Closing the main window minimizes it to the taskbar (its button keeps showing the battery).</summary>
    public bool CloseToTaskbar { get; set; }
    /// <summary>Progress bar and percentage badge on Cheddar's taskbar button.</summary>
    public bool ShowOnTaskbarButton { get; set; } = true;
    /// <summary>Experimental battery widget drawn over the taskbar.</summary>
    public bool TaskbarWidget { get; set; }
    /// <summary>0 = next to the notification area, 1 = start of the taskbar (<see cref="Cheddar.Core.Display.WidgetPosition"/>).</summary>
    public int TaskbarWidgetPosition { get; set; }
    /// <summary>The user dismissed the "pin the tray icon" guide.</summary>
    public bool PinGuideDismissed { get; set; }
    /// <summary>The "pin the tray icon" notification was already shown once.</summary>
    public bool PinGuideNotified { get; set; }

    public static readonly int[] RefreshOptions = [30, 60, 120, 300];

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
