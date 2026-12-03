using System;
using System.Collections.Generic;
using System.Linq;

namespace OfficeInstall.Services;

/// <summary>Ein Office-Programm, das sich ueber &lt;ExcludeApp ID="..."/&gt; weglassen laesst.</summary>
public sealed record OfficeApp(string Id, string NameDe, string NameEn);

/// <summary>Eine Sprache des Deployment Tools mit ihrer LCID (Teil der Dateinamen im Offline-Bestand).</summary>
public sealed record OfficeLanguage(string Culture, int Lcid, string NameDe, string NameEn);

/// <summary>
/// Was fuer EINE Installation von den Vorlagen abweichen soll: Programme, die
/// wegbleiben, und Sprachen. Alles bleibt eine Angabe zur Kopie der Vorlage -
/// die XML-Dateien im Paket werden nie veraendert.
///
///   ExcludedApps       - wird zu den &lt;ExcludeApp&gt; der Vorlage HINZUGEFUEGT.
///                        Was die Vorlage schon weglaesst (z.B. Skype for
///                        Business), bleibt weggelassen.
///   Languages          - ersetzt die &lt;Language&gt; der Produkte; die erste ist
///                        die Hauptsprache. null oder leer: wie in der Vorlage.
///   ProofingLanguages  - Korrekturhilfen ohne die ganze Oberflaeche, als
///                        eigenes Produkt "ProofingTools".
/// </summary>
public sealed record InstallCustomization(
    IReadOnlyList<string>? ExcludedApps = null,
    IReadOnlyList<string>? Languages = null,
    IReadOnlyList<string>? ProofingLanguages = null)
{
    public bool HasExcludedApps => ExcludedApps is { Count: > 0 };

    public bool HasLanguages => Languages is { Count: > 0 };

    public bool HasProofing => ProofingLanguages is { Count: > 0 };

    public bool ChangesLanguages => HasLanguages || HasProofing;

    public bool IsEmpty => !HasExcludedApps && !ChangesLanguages;

    /// <summary>
    /// Alle Sprachen, deren Dateien eine Offline-Installation braucht. Ohne
    /// eigene Office-Sprachen zaehlen die der Vorlage - die stehen nicht hier,
    /// deshalb nur die Korrekturhilfen.
    /// </summary>
    public IReadOnlyList<string> RequiredCultures =>
        (Languages ?? Array.Empty<string>())
        .Concat(ProofingLanguages ?? Array.Empty<string>())
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    /// <summary>Dasselbe nur mit den Sprachen - fuer das Herunterladen, wo Programme keine Rolle spielen.</summary>
    public InstallCustomization? LanguagesOnly()
        => ChangesLanguages ? this with { ExcludedApps = null } : null;
}

/// <summary>Die Programme, die sich in der Oberflaeche abwaehlen lassen.</summary>
public static class OfficeApps
{
    /// <summary>
    /// Reihenfolge wie in der Oberflaeche. Skype for Business (Lync) und der
    /// alte OneDrive-for-Business-Client (Groove) fehlen bewusst: Die Vorlagen
    /// lassen sie ohnehin weg - ein Haken davor waere irrefuehrend.
    /// </summary>
    public static IReadOnlyList<OfficeApp> All { get; } = new[]
    {
        new OfficeApp("Word", "Word", "Word"),
        new OfficeApp("Excel", "Excel", "Excel"),
        new OfficeApp("PowerPoint", "PowerPoint", "PowerPoint"),
        new OfficeApp("Outlook", "Outlook (klassisch)", "Outlook (classic)"),
        new OfficeApp("OutlookForWindows", "Outlook (neu)", "Outlook (new)"),
        new OfficeApp("OneNote", "OneNote", "OneNote"),
        new OfficeApp("Access", "Access", "Access"),
        new OfficeApp("Publisher", "Publisher", "Publisher"),
        new OfficeApp("Teams", "Teams", "Teams"),
        new OfficeApp("OneDrive", "OneDrive", "OneDrive")
    };

    /// <summary>Die Auswahl "nur Word, Excel, PowerPoint".</summary>
    public static IReadOnlyList<string> Essentials { get; } = new[] { "Word", "Excel", "PowerPoint" };

    public static OfficeApp? Find(string id)
        => All.FirstOrDefault(a => string.Equals(a.Id, id, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Die Sprachen, die sich in der Oberflaeche waehlen lassen.</summary>
public static class OfficeLanguages
{
    public static IReadOnlyList<OfficeLanguage> All { get; } = new[]
    {
        new OfficeLanguage("de-de", 1031, "Deutsch", "German"),
        new OfficeLanguage("en-us", 1033, "Englisch (USA)", "English (US)"),
        new OfficeLanguage("en-gb", 2057, "Englisch (UK)", "English (UK)"),
        new OfficeLanguage("fr-fr", 1036, "Französisch", "French"),
        new OfficeLanguage("it-it", 1040, "Italienisch", "Italian"),
        new OfficeLanguage("es-es", 3082, "Spanisch", "Spanish"),
        new OfficeLanguage("nl-nl", 1043, "Niederländisch", "Dutch"),
        new OfficeLanguage("pl-pl", 1045, "Polnisch", "Polish"),
        new OfficeLanguage("pt-pt", 2070, "Portugiesisch", "Portuguese"),
        new OfficeLanguage("cs-cz", 1029, "Tschechisch", "Czech"),
        new OfficeLanguage("tr-tr", 1055, "Türkisch", "Turkish"),
        new OfficeLanguage("ru-ru", 1049, "Russisch", "Russian"),
        new OfficeLanguage("uk-ua", 1058, "Ukrainisch", "Ukrainian")
    };

    public static OfficeLanguage? Find(string culture)
        => All.FirstOrDefault(l => string.Equals(l.Culture, culture, StringComparison.OrdinalIgnoreCase));
}
