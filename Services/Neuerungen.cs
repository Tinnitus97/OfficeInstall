using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace OfficeInstall.Services;

/// <summary>Ein Stueck Text mit einheitlicher Auszeichnung.</summary>
public sealed record TextStueck(string Text, bool Fett, bool Code, bool Kursiv = false);

/// <summary>Eine Zeile der Neuerungen: Zwischenueberschrift oder Aufzaehlungspunkt.</summary>
public sealed record NeuerungsZeile(bool IstUeberschrift, IReadOnlyList<TextStueck> Stuecke, bool Eingerueckt = false);

/// <summary>Alles, was in einer Fassung neu ist.</summary>
public sealed record FassungsNeuerungen(string Fassung, string Datum, IReadOnlyList<NeuerungsZeile> Zeilen);

/// <summary>
/// "Neu in Version ..." - einmal, beim ersten Start nach einem Update.
///
/// DER TEXT ist das CHANGELOG.md aus dem Repository, eingebettet in die EXE.
/// Es gibt keine zweite Datei, die jemand mitpflegen muesste. Was nur den Bau
/// des Programms betrifft, steht dort unter "### Intern" (oder
/// "### Dokumentation") und wird nicht angezeigt.
///
/// WORAN EIN UPDATE ZU ERKENNEN IST. Den Austausch stoesst die ALTE Fassung an.
/// Sie hinterlaesst vorher im Arbeitsordner des Updates (Temp-Ordner) ihre
/// eigene Nummer. Die neue Fassung findet sie beim ersten Start.
///
/// Fassungen von vor dieser Klasse tun das noch nicht. Fuer sie gibt es
/// <c>ohneMerker</c>: ein Zeichen, das ihr Update ohnehin hinterlaesst.
///
/// WARUM ES NICHT WIEDERKOMMT: Der Merker wird verbraucht, BEVOR etwas
/// angezeigt wird. Laesst er sich nicht verbrauchen, wird nichts angezeigt.
/// Und er liegt auf dem PC, nicht beim Programm: An jedem anderen PC gibt es
/// ihn nicht.
///
/// Uebernommen vom COMPULAN Skript-Launcher.
/// </summary>
public static class Neuerungen
{
    /// <summary>Name der eingebetteten Ressource.</summary>
    public const string Ressource = "CHANGELOG.md";

    /// <summary>
    /// Dasselbe auf Englisch - fuer die Oberflaeche auf Englisch. Es beginnt mit
    /// der Fassung, die das Fenster brachte; aelteres zeigt es nie an.
    /// </summary>
    public const string RessourceEnglisch = "CHANGELOG.en.md";

    /// <summary>Abschnitte im Changelog, die nicht angezeigt werden.</summary>
    private static readonly string[] NichtAnzeigen = { "Intern", "Internal", "Dokumentation", "Documentation" };

    private const string VorherDatei = "vorher.txt";

    /// <summary>
    /// So alt darf das Zeichen eines Updates ohne Merker hoechstens sein. Ein
    /// uralter Rest eines gescheiterten Downloads ist kein Update.
    /// </summary>
    private static readonly TimeSpan Frisch = TimeSpan.FromMinutes(10);

    /// <summary>Arbeitsordner des Updates: Hier legt die alte Fassung den Merker ab.</summary>
    public static string Arbeitsordner => UpdateService.WorkFolder;

    /// <summary>
    /// Welche Fassung zuletzt vorgestellt wurde - fuer die Erkennung ohne
    /// Merker. Liegt neben dem Arbeitsordner, nicht darin: Der wird nach dem
    /// Update aufgeraeumt.
    /// </summary>
    public static string GezeigtDatei => Path.Combine(Path.GetTempPath(), "OfficeInstall-Neuerungen.txt");

    // ------------------------------------------------------------ Erkennen

    /// <summary>Vor dem Update: welche Fassung gerade laeuft.</summary>
    public static void MerkeVorher(string fassung, string? ordner = null)
    {
        try
        {
            ordner ??= Arbeitsordner;
            Directory.CreateDirectory(ordner);
            File.WriteAllText(Path.Combine(ordner, VorherDatei), fassung);
        }
        catch { /* dann eben ohne Neuerungen - das Update ist wichtiger */ }
    }

    /// <summary>
    /// true genau einmal nach einem Update. <paramref name="vorher"/> ist die
    /// Fassung davor oder null, wenn die alte sie nicht hinterlassen hat.
    /// <paramref name="ohneMerker"/> erkennt das Update einer Fassung, die
    /// noch keinen Merker schreibt (null: gar nicht).
    /// </summary>
    public static bool FrischAktualisiert(string aktuell, out string? vorher, Func<bool>? ohneMerker = null,
                                          string? ordner = null, string? gezeigt = null)
    {
        vorher = null;
        try
        {
            ordner ??= Arbeitsordner;
            gezeigt ??= GezeigtDatei;

            var merker = Path.Combine(ordner, VorherDatei);
            if (File.Exists(merker))
            {
                var alt = File.ReadAllText(merker).Trim();
                File.Delete(merker);

                // Dieselbe Nummer: Das Update wurde abgebrochen oder ist
                // gescheitert, es laeuft noch die alte Fassung.
                if (!IstNeuer(aktuell, alt)) return false;

                Vermerke(gezeigt, aktuell);
                vorher = alt;
                return true;
            }

            if (ohneMerker is null) return false;
            if (File.Exists(gezeigt) && File.ReadAllText(gezeigt).Trim() == aktuell) return false;
            if (!ohneMerker()) return false;

            Vermerke(gezeigt, aktuell);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Fuer <c>ohneMerker</c>: Liegt die eben eingespielte EXE noch frisch im
    /// Arbeitsordner - und traegt sie genau diese Nummer?
    /// </summary>
    public static bool FrischGeladen(string exe, string aktuell)
    {
        if (!File.Exists(exe)) return false;
        if (DateTime.UtcNow - File.GetLastWriteTimeUtc(exe) > Frisch) return false;
        var nummer = FileVersionInfo.GetVersionInfo(exe).ProductVersion;
        return nummer is not null && Zahlenteil(nummer) == aktuell;
    }

    /// <summary>Fuer <c>ohneMerker</c>: Ist der Ordner da und wenige Minuten alt?</summary>
    public static bool FrischerOrdner(string ordner)
        => Directory.Exists(ordner) && DateTime.UtcNow - Directory.GetLastWriteTimeUtc(ordner) <= Frisch;

    private static void Vermerke(string datei, string fassung)
    {
        try { File.WriteAllText(datei, fassung); } catch { /* der Merker ist schon verbraucht */ }
    }

    /// <summary>"1.2.0+abc" und "v1.2.0" -> "1.2.0".</summary>
    public static string Zahlenteil(string nummer)
    {
        var text = nummer.Trim().TrimStart('v', 'V');
        var ende = 0;
        while (ende < text.Length && (char.IsAsciiDigit(text[ende]) || text[ende] == '.')) ende++;
        return text[..ende].TrimEnd('.');
    }

    /// <summary>true, wenn <paramref name="a"/> eine hoehere Nummer ist als <paramref name="b"/>.</summary>
    public static bool IstNeuer(string? a, string? b)
        => a is not null && b is not null
           && Version.TryParse(Zahlenteil(a), out var va)
           && Version.TryParse(Zahlenteil(b), out var vb)
           && va > vb;

    // ------------------------------------------------------------ Lesen

    /// <summary>
    /// Was seit <paramref name="vorher"/> neu ist, neueste Fassung zuerst - in
    /// der Sprache der Oberflaeche. Ohne bekannte Vorfassung nur das der
    /// aktuellen.
    /// </summary>
    public static IReadOnlyList<FassungsNeuerungen> Seit(string? vorher, string aktuell)
        => Seit(vorher, aktuell, Localizer.I.Lang == AppLang.En);

    /// <summary>
    /// Wie oben, die Sprache ausdruecklich. Ausgewaehlt wird nach dem deutschen
    /// Changelog. Auf Englisch steht dann jede Fassung aus CHANGELOG.en.md, die
    /// es dort gibt; aeltere gibt es nur auf Deutsch und erscheinen so.
    /// </summary>
    public static IReadOnlyList<FassungsNeuerungen> Seit(string? vorher, string aktuell, bool englisch)
    {
        try
        {
            var deutsch = Auswaehlen(Lies(Text(Ressource)), vorher, aktuell);
            return englisch ? Uebersetzt(deutsch, Lies(Text(RessourceEnglisch))) : deutsch;
        }
        catch
        {
            return Array.Empty<FassungsNeuerungen>();
        }
    }

    /// <summary>
    /// Jede Fassung auf Englisch, die es in <paramref name="englisch"/> mit
    /// sichtbaren Punkten gibt; die uebrigen bleiben deutsch.
    /// </summary>
    public static IReadOnlyList<FassungsNeuerungen> Uebersetzt(
        IReadOnlyList<FassungsNeuerungen> deutsch, IEnumerable<FassungsNeuerungen> englisch)
    {
        var en = new Dictionary<string, FassungsNeuerungen>();
        foreach (var f in englisch)
            if (f.Zeilen.Count > 0) en.TryAdd(f.Fassung, f);
        return deutsch.Select(f => en.TryGetValue(f.Fassung, out var e) ? e : f).ToList();
    }

    /// <summary>Der Text einer eingebetteten Datei - leer, wenn sie fehlt.</summary>
    private static string Text(string ressource)
    {
        using var stream = typeof(Neuerungen).Assembly.GetManifestResourceStream(ressource);
        if (stream is null) return "";
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static IReadOnlyList<FassungsNeuerungen> Auswaehlen(
        IEnumerable<FassungsNeuerungen> alle, string? vorher, string aktuell)
        => alle.Where(f => f.Zeilen.Count > 0
                        && (string.IsNullOrWhiteSpace(vorher)
                            ? f.Fassung == aktuell
                            : IstNeuer(f.Fassung, vorher) && !IstNeuer(f.Fassung, aktuell)))
               .ToList();

    /// <summary>
    /// Liest das Changelog. Verstanden wird genau das, was darin vorkommt:
    /// "## [1.2.3] - Datum", "### Rubrik", "- Punkt" mit eingerueckten
    /// Folgezeilen und "  - Unterpunkten", dazu fett, kursiv, `Code` und Links.
    /// </summary>
    public static IReadOnlyList<FassungsNeuerungen> Lies(string markdown)
    {
        var fassungen = new List<FassungsNeuerungen>();
        List<NeuerungsZeile>? zeilen = null;   // null = keine Fassung, z.B. "[Unveroeffentlicht]"
        string? rubrik = null;                 // wird erst mit ihrem ersten Punkt uebernommen
        var intern = false;
        StringBuilder? punkt = null;
        var unterpunkt = false;

        void PunktFertig()
        {
            if (punkt is null) return;
            if (rubrik is not null)
            {
                zeilen!.Add(new NeuerungsZeile(true, new[] { new TextStueck(rubrik, true, false) }));
                rubrik = null;
            }
            zeilen!.Add(new NeuerungsZeile(false, Zerlege(punkt.ToString()), unterpunkt));
            punkt = null;
        }

        foreach (var roh in markdown.Replace("\r\n", "\n").Split('\n'))
        {
            var zeile = roh.TrimEnd();

            if (zeile.StartsWith("## ", StringComparison.Ordinal))
            {
                PunktFertig();
                (zeilen, rubrik, intern) = (null, null, false);

                var auf = zeile.IndexOf('[');
                var zu = zeile.IndexOf(']');
                if (auf < 0 || zu < auf) continue;
                var nummer = zeile[(auf + 1)..zu];
                if (Zahlenteil(nummer) != nummer || nummer.Length == 0) continue;

                zeilen = new List<NeuerungsZeile>();
                fassungen.Add(new FassungsNeuerungen(nummer, zeile[(zu + 1)..].Trim(' ', '-', '–', '—'), zeilen));
            }
            else if (zeile.StartsWith("### ", StringComparison.Ordinal))
            {
                PunktFertig();
                rubrik = zeile[4..].Trim();
                intern = Array.Exists(NichtAnzeigen, n => string.Equals(n, rubrik, StringComparison.OrdinalIgnoreCase));
            }
            else if (zeilen is null || intern)
            {
                // Kopf der Datei, Unveroeffentlichtes, Internes
            }
            else if (zeile.StartsWith("- ", StringComparison.Ordinal))
            {
                PunktFertig();
                punkt = new StringBuilder(zeile[2..].Trim());
                unterpunkt = false;
            }
            else if (punkt is not null && zeile.StartsWith("  ", StringComparison.Ordinal)
                     && zeile.TrimStart().StartsWith("- ", StringComparison.Ordinal))
            {
                PunktFertig();
                punkt = new StringBuilder(zeile.TrimStart()[2..].Trim());
                unterpunkt = true;
            }
            else if (punkt is not null && zeile.StartsWith("  ", StringComparison.Ordinal) && zeile.Trim().Length > 0)
            {
                punkt.Append(' ').Append(zeile.Trim());
            }
            else
            {
                PunktFertig();
            }
        }

        PunktFertig();
        return fassungen;
    }

    private static List<TextStueck> Zerlege(string text)
    {
        var stuecke = new List<TextStueck>();
        var teil = new StringBuilder();
        var fett = false;
        var kursiv = false;
        var code = false;

        void Fertig()
        {
            if (teil.Length > 0) stuecke.Add(new TextStueck(teil.ToString(), fett, code, kursiv));
            teil.Clear();
        }

        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '`')
            {
                Fertig();
                code = !code;
            }
            else if (!code && text[i] == '*' && i + 1 < text.Length && text[i + 1] == '*')
            {
                Fertig();
                fett = !fett;
                i++;
            }
            else if (!code && text[i] == '*')
            {
                // Ein einzelner Stern ist nur Auszeichnung, wenn er am Wort
                // haengt: "*so*" ja, "5 * 3" nein.
                var oeffnet = !kursiv && i + 1 < text.Length && !char.IsWhiteSpace(text[i + 1]);
                var schliesst = kursiv && i > 0 && !char.IsWhiteSpace(text[i - 1]);
                if (oeffnet || schliesst)
                {
                    Fertig();
                    kursiv = !kursiv;
                }
                else
                {
                    teil.Append('*');
                }
            }
            else if (!code && text[i] == '[' && text.IndexOf("](", i, StringComparison.Ordinal) is var mitte and > 0
                     && text.IndexOf(')', mitte) is var ende and > 0)
            {
                teil.Append(text, i + 1, mitte - i - 1);   // vom Link nur die Beschriftung
                i = ende;
            }
            else
            {
                teil.Append(text[i]);
            }
        }

        Fertig();
        return stuecke;
    }
}
