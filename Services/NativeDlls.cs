using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace OfficeInstall.Services;

/// <summary>
/// Stellt die nativen DLLs bereit, die in der EXE stecken (Skia, HarfBuzz,
/// ANGLE - die Grafik von Avalonia).
///
/// WOZU: Mit Native AOT gebaut, enthaelt die EXE nur .NET-Code. Die Grafik-DLLs
/// laegen als Dateien daneben - verteilt wird aber genau EINE EXE.
/// Bauart.targets bettet sie deshalb gepackt ein, und diese Klasse legt sie vor
/// dem ersten Fenster in den Temp-Ordner. In jeder anderen Bauart ist nichts
/// eingebettet und hier passiert nichts.
///
/// WARUM MIT PRUEFSUMME: OfficeInstall laeuft als Administrator.
/// Den Temp-Ordner darf jedes Programm des
/// Benutzers beschreiben. Eine dort liegende DLL wird deshalb nie einfach
/// geglaubt:
///
///   - Ihre Pruefsumme muss stimmen, sonst wird sie neu ausgepackt.
///   - Geprueft und geladen wird bei gesperrter Datei. Zwischen Pruefen und
///     Laden kann sie niemand austauschen.
///   - Was sie selbst nachlaedt, kommt nur aus System32 - nicht aus dem
///     Ordner, in dem sie liegt.
///   - Und das Programm bekommt genau sie. .NET sucht eine Bibliothek, die
///     per DllImport nur mit Namen angegeben ist ("libSkiaSharp"), ZUERST
///     neben der EXE; dass sie schon geladen ist, zaehlt erst danach. Laege
///     dort eine fremde DLL dieses Namens - auf dem Stick, im Download-Ordner -,
///     liefe ihr Code in diesem Programm. Fuer die Assemblys, die
///     Bereitstellen nennt, loest deshalb ein eigener Resolver diese Namen auf.
///
/// Uebernommen vom COMPULAN Skript-Launcher.
/// </summary>
public static class NativeDlls
{
    /// <summary>Ressourcen heissen "nativ/[sha256]/[Dateiname]".</summary>
    private const string Praefix = "nativ";

    /// <summary>
    /// Unterordner im Temp-Ordner. Nicht "OfficeInstall": Den raeumt
    /// TempWorkspace.ClearStale beim Start auf.
    /// </summary>
    private const string Ordnername = "OfficeInstall-Grafik";

    /// <summary>Haelt die Dateien gesperrt, solange das Programm laeuft.</summary>
    private static readonly List<FileStream> Gesperrt = new();

    /// <summary>Die geladenen DLLs, nach Dateinamen ohne ".dll".</summary>
    private static readonly Dictionary<string, IntPtr> Geladen = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Packt aus und laedt. Muss vor dem ersten Avalonia-Aufruf laufen.
    /// <paramref name="umleiten"/>: die Assemblys, deren DllImports auf diese
    /// DLLs zeigen (SkiaSharp, HarfBuzzSharp, Avalonia.HarfBuzz, Avalonia.Win32).
    /// Ihre Importe bekommen genau die hier gepruefte DLL - nie eine, die neben
    /// der EXE liegt.
    /// </summary>
    public static void Bereitstellen(params Assembly[] umleiten)
    {
        var asm = typeof(NativeDlls).Assembly;
        var dlls = asm.GetManifestResourceNames()
            .Select(ressource => (Ressource: ressource, Teile: ressource.Split('/')))
            .Where(d => d.Teile.Length == 3 && d.Teile[0] == Praefix)
            .ToArray();
        if (dlls.Length == 0) return;

        // Der Temp-Ordner kann voll, umgeleitet oder gesperrt sein - dann der
        // Ordner fuer Programmdaten.
        Exception? grund = null;
        foreach (var basis in new[]
                 {
                     Path.GetTempPath(),
                     Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
                 })
        {
            if (string.IsNullOrEmpty(basis)) continue;

            var offen = new FileStream?[dlls.Length];
            try
            {
                Parallel.For(0, dlls.Length, i =>
                {
                    var (ressource, teile) = dlls[i];
                    var ordner = Path.Combine(basis, Ordnername, Praefix, teile[1][..16]);
                    offen[i] = Auspacken(() => asm.GetManifestResourceStream(ressource)!,
                                         teile[1], Path.Combine(ordner, teile[2]));
                });

                foreach (var datei in offen) Geladen[Path.GetFileNameWithoutExtension(datei!.Name)] = Laden(datei.Name);
                Gesperrt.AddRange(offen!);
                foreach (var assembly in umleiten) NativeLibrary.SetDllImportResolver(assembly, Aufloesen);
                return;
            }
            catch (Exception ex)
            {
                foreach (var datei in offen) datei?.Dispose();
                grund = ex is AggregateException { InnerException: { } innen } ? innen : ex;
            }
        }

        throw new InvalidOperationException(
            $"Die Grafik-DLLs liessen sich nicht bereitstellen: {grund?.Message}", grund);
    }

    /// <summary>
    /// Sorgt dafuer, dass unter <paramref name="ziel"/> genau die Datei mit der
    /// Pruefsumme <paramref name="sha256"/> liegt. Zurueck kommt sie geoeffnet:
    /// Solange der Aufrufer sie haelt, kann sie niemand aendern oder loeschen.
    /// </summary>
    public static FileStream Auspacken(Func<Stream> gepackt, string sha256, string ziel)
    {
        if (OeffneWennRichtig(ziel, sha256) is { } vorhanden) return vorhanden;

        Directory.CreateDirectory(Path.GetDirectoryName(ziel)!);

        // Erst unter anderem Namen, dann umbenennen: Eine halb geschriebene
        // Datei liegt so nie unter dem richtigen Namen.
        var vorlaeufig = $"{ziel}.{Guid.NewGuid():N}";
        try
        {
            using (var rein = new BrotliStream(gepackt(), CompressionMode.Decompress))
            using (var raus = File.Create(vorlaeufig))
                rein.CopyTo(raus, 1 << 20);

            try { File.Move(vorlaeufig, ziel, overwrite: true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Ein zweiter Start war schneller und haelt die Datei schon.
                // Ob es die richtige ist, prueft die naechste Zeile.
            }
        }
        finally
        {
            try { File.Delete(vorlaeufig); } catch { /* bleibt im Temp-Ordner */ }
        }

        return OeffneWennRichtig(ziel, sha256)
               ?? throw new InvalidDataException($"{ziel} hat nicht die erwartete Pruefsumme.");
    }

    private static FileStream? OeffneWennRichtig(string pfad, string sha256)
    {
        FileStream? datei = null;
        try
        {
            if (!File.Exists(pfad)) return null;

            // FileShare.Read: lesen und laden duerfen andere, schreiben nicht.
            datei = new FileStream(pfad, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
            if (Convert.ToHexString(SHA256.HashData(datei)).Equals(sha256, StringComparison.OrdinalIgnoreCase))
                return datei;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nicht lesbar ist wie nicht vorhanden.
        }

        datei?.Dispose();
        return null;
    }

    /// <summary>
    /// Der DllImport-Resolver: eine der bereitgestellten DLLs, egal ob mit oder
    /// ohne ".dll" verlangt. Jeder andere Name geht den gewoehnlichen Weg.
    /// </summary>
    public static IntPtr Aufloesen(string name, Assembly assembly, DllImportSearchPath? suchpfad)
        => Geladen.TryGetValue(Path.GetFileNameWithoutExtension(name), out var modul) ? modul : IntPtr.Zero;

    private static IntPtr Laden(string pfad)
    {
        const uint nurSystem32 = 0x00000800; // LOAD_LIBRARY_SEARCH_SYSTEM32
        // Wie bei NativeLibrary.Load: Ist die Datei kaputt, zeigt Windows sonst
        // ein eigenes Fenster ("Ungueltiges Bild") und wartet auf OK, bevor die
        // Meldung unten kommt. Danach gilt wieder, was vorher galt.
        SetThreadErrorMode(KeineFenster, out var vorher);
        IntPtr modul;
        int fehler;
        try
        {
            modul = LoadLibraryExW(pfad, IntPtr.Zero, nurSystem32);
            fehler = Marshal.GetLastPInvokeError();
        }
        finally { SetThreadErrorMode(vorher, out _); }
        if (modul == IntPtr.Zero)
            throw new DllNotFoundException(
                $"{Path.GetFileName(pfad)} liess sich nicht laden (Windows-Fehler {fehler}).");
        return modul;
    }

    /// <summary>SEM_FAILCRITICALERRORS | SEM_NOOPENFILEERRORBOX - so laedt auch .NET selbst.</summary>
    internal const uint KeineFenster = 0x0001 | 0x8000;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    private static extern IntPtr LoadLibraryExW(string pfad, IntPtr reserviert, uint schalter);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern int SetThreadErrorMode(uint neu, out uint vorher);
}
