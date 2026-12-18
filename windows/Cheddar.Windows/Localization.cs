using System.Globalization;
using System.Resources;

namespace Cheddar.Windows;

/// <summary>
/// UI localization. Keys are the English source text (<c>Strings.resx</c>); translations live in
/// <c>Strings.es.resx</c>, <c>Strings.pt-BR.resx</c> and <c>Strings.zh-Hans.resx</c> and are compiled into
/// satellite assemblies that the single-file exe bundles. A missing translation falls back to English.
/// The command-line mode is intentionally not localized so issue reports stay uniform.
/// </summary>
internal static class L
{
    private static readonly ResourceManager Resources = new("Cheddar.Windows.Strings", typeof(L).Assembly);

    public static string T(string key)
    {
        try { return Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key; }
        catch (MissingManifestResourceException) { return key; }
    }

    public static string T(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, T(key), args);

    /// <summary>Languages offered in Preferences: empty code = follow Windows.</summary>
    public static readonly (string Code, string Name)[] Languages =
    [
        ("", ""), ("en", "English"), ("es", "Español"), ("pt-BR", "Português (Brasil)"), ("zh-Hans", "简体中文"),
    ];

    public static string LanguageName(string code) => code == "" ? T("Automatic (Windows)") : Languages.First(l => l.Code == code).Name;

    /// <summary>Language setting Cheddar started with: another one needs a restart.</summary>
    public static string Applied { get; private set; } = "";

    /// <summary>Applies the language chosen in the settings before any window is created.</summary>
    public static void Apply(string? code)
    {
        Applied = code ?? "";
        if (string.IsNullOrEmpty(code)) return;
        try
        {
            var culture = CultureInfo.GetCultureInfo(code);
            CultureInfo.DefaultThreadCurrentUICulture = culture;
            CultureInfo.CurrentUICulture = culture;
        }
        catch (CultureNotFoundException)
        {
            // Unknown code in settings.json: keep the Windows language.
        }
    }
}
