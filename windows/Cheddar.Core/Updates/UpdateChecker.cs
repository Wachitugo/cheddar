using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;

namespace Cheddar.Core.Updates;

/// <summary>How this copy of Cheddar was installed: with the installer (Cheddar-Setup.exe) or the portable zip.</summary>
public enum Distribution { Portable, Installer }

/// <summary>Release asset names and the choice of which one to offer for an update.</summary>
public static class ReleaseAssets
{
    public const string SetupX64 = "Cheddar-Setup.exe";
    public const string SetupArm64 = "Cheddar-Setup-arm64.exe";
    public const string ZipX64 = "Cheddar-Windows.zip";
    public const string ZipArm64 = "Cheddar-Windows-arm64.zip";

    /// <summary>Assets to look for, best first: same distribution and architecture, then the other format, then x64.</summary>
    public static IReadOnlyList<string> Preferred(Distribution distribution, bool arm64)
    {
        var setup = arm64 ? SetupArm64 : SetupX64;
        var zip = arm64 ? ZipArm64 : ZipX64;
        var list = distribution == Distribution.Installer ? new List<string> { setup, zip } : new List<string> { zip, setup };
        if (arm64) list.AddRange(distribution == Distribution.Installer ? new[] { SetupX64, ZipX64 } : new[] { ZipX64, SetupX64 });
        return list;
    }

    /// <summary>Picks the download URL from <c>(name, url)</c> pairs, or <c>null</c> if the release has no Windows asset.</summary>
    public static string? Choose(IEnumerable<(string Name, string Url)> assets, Distribution distribution, bool arm64)
    {
        var byName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, url) in assets)
            if (!string.IsNullOrEmpty(url)) byName.TryAdd(name, url);
        foreach (var name in Preferred(distribution, arm64))
            if (byName.TryGetValue(name, out var url)) return url;
        return null;
    }

    /// <summary>
    /// The installer writes <c>HKCU\Software\Cheddar\InstallDir</c>. This copy counts as installed when it runs from that folder.
    /// </summary>
    public static Distribution Detect(string? processPath, string? installDir)
    {
        if (string.IsNullOrEmpty(processPath) || string.IsNullOrEmpty(installDir)) return Distribution.Portable;
        var dir = Path.GetDirectoryName(Path.GetFullPath(processPath)) ?? "";
        var installed = Path.GetFullPath(installDir).TrimEnd('\\', '/');
        return string.Equals(dir.TrimEnd('\\', '/'), installed, StringComparison.OrdinalIgnoreCase) ? Distribution.Installer : Distribution.Portable;
    }
}

/// <summary>Una versión publicada en GitHub Releases.</summary>
public sealed record ReleaseInfo(string Tag, SemVersion Version, string Name, string Notes, string HtmlUrl, string? DownloadUrl);

/// <summary>Versión semántica simple: <c>MAJOR.MINOR.PATCH[-sufijo]</c> (con o sin "v" delante).</summary>
public readonly record struct SemVersion(int Major, int Minor, int Patch, string PreRelease) : IComparable<SemVersion>
{
    public static SemVersion? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var s = text.Trim().TrimStart('v', 'V');
        var plus = s.IndexOf('+');
        if (plus >= 0) s = s[..plus];
        var dash = s.IndexOf('-');
        var pre = dash >= 0 ? s[(dash + 1)..] : "";
        var core = (dash >= 0 ? s[..dash] : s).Split('.');
        if (core.Length is < 1 or > 3) return null;
        var numbers = new int[3];
        for (var i = 0; i < core.Length; i++)
        {
            if (!int.TryParse(core[i], out numbers[i]) || numbers[i] < 0) return null;
        }
        return new SemVersion(numbers[0], numbers[1], numbers[2], pre);
    }

    /// <summary>Orden semver: números primero; una pre-release (<c>-beta</c>) es menor que la versión final.</summary>
    public int CompareTo(SemVersion other)
    {
        var c = Major.CompareTo(other.Major);
        if (c != 0) return c;
        c = Minor.CompareTo(other.Minor);
        if (c != 0) return c;
        c = Patch.CompareTo(other.Patch);
        if (c != 0) return c;
        var thisFinal = PreRelease.Length == 0;
        var otherFinal = other.PreRelease.Length == 0;
        if (thisFinal && otherFinal) return 0;
        if (thisFinal) return 1;
        if (otherFinal) return -1;
        return ComparePre(PreRelease, other.PreRelease);
    }

    private static int ComparePre(string a, string b)
    {
        var pa = a.Split('.');
        var pb = b.Split('.');
        for (var i = 0; i < Math.Min(pa.Length, pb.Length); i++)
        {
            var na = int.TryParse(pa[i], out var ia);
            var nb = int.TryParse(pb[i], out var ib);
            var c = (na, nb) switch
            {
                (true, true) => ia.CompareTo(ib),
                (true, false) => -1,
                (false, true) => 1,
                _ => string.CompareOrdinal(pa[i], pb[i]),
            };
            if (c != 0) return Math.Sign(c);
        }
        return pa.Length.CompareTo(pb.Length);
    }

    public static bool operator >(SemVersion a, SemVersion b) => a.CompareTo(b) > 0;
    public static bool operator <(SemVersion a, SemVersion b) => a.CompareTo(b) < 0;

    public override string ToString() => PreRelease.Length == 0 ? $"{Major}.{Minor}.{Patch}" : $"{Major}.{Minor}.{Patch}-{PreRelease}";
}

/// <summary>Consulta GitHub Releases para avisar de versiones nuevas. Solo lectura: no descarga nada por sí solo.</summary>
public static class UpdateChecker
{
    public const string Repository = "Wachitugo/cheddar";
    public const string AssetName = ReleaseAssets.ZipX64;

    /// <summary>How this copy was installed. Set at startup by the app (reads the installer's registry value).</summary>
    public static Distribution CurrentDistribution { get; set; } = Distribution.Portable;

    public static bool IsArm64 => System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture == System.Runtime.InteropServices.Architecture.Arm64;
    public static readonly string LatestApiUrl = $"https://api.github.com/repos/{Repository}/releases/latest";
    public static readonly string ReleasesPageUrl = $"https://github.com/{Repository}/releases";

    /// <summary>Versión de esta app (InformationalVersion del ensamblado, p. ej. <c>1.1.0-beta</c>).</summary>
    public static SemVersion CurrentVersion
    {
        get
        {
            var assembly = Assembly.GetEntryAssembly() ?? typeof(UpdateChecker).Assembly;
            var info = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            return SemVersion.Parse(info) ?? SemVersion.Parse(assembly.GetName().Version?.ToString(3)) ?? new SemVersion(0, 0, 0, "");
        }
    }

    /// <summary>Devuelve la última versión publicada si es más nueva que <paramref name="current"/>; si no, <c>null</c>.</summary>
    public static async Task<ReleaseInfo?> CheckAsync(SemVersion current, CancellationToken cancellation = default)
    {
        var latest = await FetchLatestAsync(cancellation).ConfigureAwait(false);
        return latest is not null && ShouldNotify(latest.Version, latest.DownloadUrl is not null, current) ? latest : null;
    }

    public static bool IsNewer(SemVersion candidate, SemVersion current) => candidate > current;

    /// <summary>
    /// Avisar solo si la versión publicada es más nueva. Excepción: si el release no trae el zip de Windows y solo
    /// "gana" por el sufijo (p. ej. release macOS <c>1.1.0</c> frente a esta beta <c>1.1.0-beta</c>), no es una
    /// actualización real para Windows y no se avisa.
    /// </summary>
    public static bool ShouldNotify(SemVersion candidate, bool hasWindowsAsset, SemVersion current)
    {
        if (!IsNewer(candidate, current)) return false;
        var sameCore = candidate.Major == current.Major && candidate.Minor == current.Minor && candidate.Patch == current.Patch;
        return hasWindowsAsset || !sameCore;
    }

    public static async Task<ReleaseInfo?> FetchLatestAsync(CancellationToken cancellation = default)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Cheddar-Windows", CurrentVersion.ToString()));
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using var response = await http.GetAsync(LatestApiUrl, cancellation).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        var json = await response.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false);
        return ParseRelease(json);
    }

    /// <summary>Interpreta la respuesta de <c>/releases/latest</c>. Ignora drafts y pre-releases.</summary>
    public static ReleaseInfo? ParseRelease(string json) => ParseRelease(json, CurrentDistribution, IsArm64);

    /// <summary>Same as <see cref="ParseRelease(string)"/>, choosing the asset for a given distribution and architecture.</summary>
    public static ReleaseInfo? ParseRelease(string json, Distribution distribution, bool arm64)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (Bool(root, "draft") || Bool(root, "prerelease")) return null;
        var tag = Str(root, "tag_name");
        if (SemVersion.Parse(tag) is not { } version) return null;
        var found = new List<(string, string)>();
        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
                found.Add((Str(asset, "name"), Str(asset, "browser_download_url")));
        }
        var download = ReleaseAssets.Choose(found, distribution, arm64);
        var html = Str(root, "html_url");
        return new ReleaseInfo(tag, version, Str(root, "name") is { Length: > 0 } n ? n : tag, Str(root, "body"),
            html.Length > 0 ? html : ReleasesPageUrl, string.IsNullOrEmpty(download) ? null : download);
    }

    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    private static bool Bool(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
}
