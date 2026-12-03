using System;
using System.Reflection;

namespace OfficeInstall.Services;

/// <summary>
/// Versionsnummer und Kennung des Programms - aus einer Quelle.
///
/// Frueher stand die Nummer zusaetzlich als Konstante im ViewModel und musste
/// bei jeder Veroeffentlichung von Hand nachgezogen werden; die Kennung fuer
/// Webanfragen hing gar bei "OfficeInstall/1.3" fest. Jetzt zaehlt allein
/// &lt;Version&gt; in OfficeInstall.csproj.
///
/// BETAS: Der Veroeffentlichungs-Workflow baut eine Beta mit
/// InformationalVersion "1.6.0-beta.1". Die Nummer selbst bleibt 1.6.0 -
/// daran haengen Vergleiche und die Kennung fuer Webanfragen. Angezeigt wird
/// "1.6.0 Beta 1", und die fertige 1.6.0 gilt fuer eine Beta als Update.
/// </summary>
public static class AppInfo
{
    /// <summary>Dreistellige Version, z.B. "1.5.0".</summary>
    public static string Version { get; } =
        typeof(AppInfo).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    /// <summary>"beta.1" bei einer Vorabfassung, sonst null.</summary>
    public static string? Prerelease { get; } = PrereleaseOf(
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    public static bool IsPrerelease => Prerelease is not null;

    /// <summary>Zum Anzeigen, z.B. "1.6.0" oder "1.6.0 Beta 1".</summary>
    public static string DisplayVersion { get; } = Describe(Version, Prerelease);

    /// <summary>Kennung fuer Webanfragen, z.B. "OfficeInstall/1.5.0".</summary>
    public static string UserAgent => "OfficeInstall/" + Version;

    /// <summary>
    /// Der Zusatz hinter dem Bindestrich: "1.6.0-beta.1+abc123" -> "beta.1".
    /// Das SDK haengt die Commit-Kennung mit "+" an - die zaehlt nicht.
    /// </summary>
    public static string? PrereleaseOf(string? informationalVersion)
    {
        if (string.IsNullOrWhiteSpace(informationalVersion)) return null;

        var text = informationalVersion.Trim();
        var plus = text.IndexOf('+');
        if (plus >= 0) text = text[..plus];

        var dash = text.IndexOf('-');
        if (dash < 0) return null;

        var suffix = text[(dash + 1)..].Trim();
        return suffix.Length > 0 ? suffix : null;
    }

    /// <summary>"1.6.0" + "beta.1" -> "1.6.0 Beta 1".</summary>
    public static string Describe(string version, string? prerelease)
    {
        if (string.IsNullOrWhiteSpace(prerelease)) return version;

        var words = prerelease.Replace('.', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < words.Length; i++)
            words[i] = char.ToUpperInvariant(words[i][0]) + words[i][1..];
        return $"{version} {string.Join(' ', words)}";
    }
}
