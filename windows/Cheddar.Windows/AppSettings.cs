using System.Text.Json;
using Microsoft.Win32;

namespace Cheddar.Windows;

/// <summary>Ajustes guardados en <c>%APPDATA%\Cheddar\settings.json</c>.</summary>
public sealed class AppSettings
{
    public int RefreshSeconds { get; set; } = 60;
    public bool ShowPercentInIcon { get; set; } = true;
    public int LowBatteryThreshold { get; set; } = 15;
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
