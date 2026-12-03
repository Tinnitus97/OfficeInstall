using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace OfficeInstall.Services;

/// <summary>
/// Eine eingelesene Konfigurationsdatei des Office Deployment Tools -
/// also genau eine installierbare Variante.
/// </summary>
public sealed class OfficeConfiguration
{
    /// <summary>Vollstaendiger Pfad der XML-Datei.</summary>
    public required string FilePath { get; init; }

    /// <summary>Ordner der Installationsbasis, in dem die Datei liegt.</summary>
    public required string BaseFolder { get; init; }

    /// <summary>Name der Installationsbasis (Current, PerpetualVL2019, ...).</summary>
    public required string ChannelFolderName { get; init; }

    /// <summary>x32 oder x64 - der Ordner eine Ebene darueber.</summary>
    public required string ArchitectureFolderName { get; init; }

    /// <summary>Produktkennung aus &lt;Product ID="..."/&gt;.</summary>
    public string? ProductId { get; init; }

    /// <summary>32 oder 64 aus OfficeClientEdition.</summary>
    public int? ClientEdition { get; init; }

    /// <summary>Kanal aus dem Attribut Channel, sofern gesetzt.</summary>
    public string? DeclaredChannel { get; init; }

    /// <summary>Sprachkennung des ersten Language-Eintrags.</summary>
    public string? Language { get; init; }

    /// <summary>true, wenn die Datei nicht gelesen oder ausgewertet werden konnte.</summary>
    public bool IsBroken { get; init; }

    public string? ErrorMessage { get; init; }

    public string FileName => Path.GetFileName(FilePath);

    public string DisplayName => OfficeProductNames.Display(ProductId);

    /// <summary>
    /// Liest eine Konfigurationsdatei ein. Eine kaputte oder fremde XML-Datei
    /// fuehrt nicht zu einer Ausnahme, sondern zu einem Eintrag mit IsBroken -
    /// der Rest des Katalogs bleibt benutzbar.
    /// </summary>
    public static OfficeConfiguration Load(string filePath)
    {
        var baseFolder = Path.GetDirectoryName(Path.GetFullPath(filePath)) ?? "";
        var channelName = Path.GetFileName(baseFolder);
        var architecture = Path.GetFileName(Path.GetDirectoryName(baseFolder) ?? "");

        try
        {
            var document = XDocument.Load(filePath);
            var add = document.Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "Add");
            var product = add?.Elements().FirstOrDefault(e => e.Name.LocalName == "Product");
            var language = product?.Elements().FirstOrDefault(e => e.Name.LocalName == "Language");

            int? edition = null;
            if (int.TryParse((string?)add?.Attribute("OfficeClientEdition"), out var parsedEdition))
                edition = parsedEdition;

            return new OfficeConfiguration
            {
                FilePath = Path.GetFullPath(filePath),
                BaseFolder = baseFolder,
                ChannelFolderName = channelName,
                ArchitectureFolderName = architecture,
                ProductId = (string?)product?.Attribute("ID"),
                ClientEdition = edition,
                DeclaredChannel = (string?)add?.Attribute("Channel"),
                Language = (string?)language?.Attribute("ID"),
                IsBroken = product is null,
                ErrorMessage = product is null
                    ? Loc.Tr("Kein <Product ID=...> in der Datei gefunden.",
                             "No <Product ID=...> found in the file.")
                    : null
            };
        }
        catch (Exception ex)
        {
            return new OfficeConfiguration
            {
                FilePath = Path.GetFullPath(filePath),
                BaseFolder = baseFolder,
                ChannelFolderName = channelName,
                ArchitectureFolderName = architecture,
                IsBroken = true,
                ErrorMessage = ex.Message
            };
        }
    }

    /// <summary>
    /// Schreibt eine Kopie der Konfiguration mit gesetztem SourcePath.
    ///
    /// WICHTIG - SourcePath allein genuegt nicht: Ohne Versionsangabe ermittelt
    /// das Deployment Tool beim CDN, welcher Build fuer den Kanal gerade der
    /// aktuelle ist, und will genau den installieren. Liegt vor Ort ein
    /// aelterer Stand, laedt es den neuen aus dem Internet - der Offline-Ordner
    /// wird dann faktisch ignoriert.
    ///
    /// Deshalb wird beim Installieren zusaetzlich die tatsaechlich vorliegende
    /// Version festgeschrieben (und dazu der Kanal, wie von Microsoft
    /// empfohlen). Erst damit ist "offline" wirklich offline.
    ///
    /// Beim Herunterladen bleibt <paramref name="pinnedVersion"/> bewusst leer -
    /// dort soll ja gerade der neueste Stand geholt werden.
    ///
    /// ZUM KANAL: Wird <paramref name="channelName"/> angegeben, wird er
    /// gesetzt - auch dann, wenn in der Vorlage bereits ein anderer steht.
    /// Massgeblich ist der Ordner, in dem die Datei liegt; dort liegen die
    /// Quelldateien genau dieser Installationsbasis. Steht in einer Datei unter
    /// PerpetualVL2019 versehentlich Channel="PerpetualVL2021", lehnt das
    /// Deployment Tool die Installation ab:
    /// "This product can't be installed on the selected update channel."
    ///
    /// ZU <paramref name="removeMsi"/>: siehe <see cref="ApplyRemoveMsi"/>.
    /// ZU <paramref name="customization"/>: siehe <see cref="ApplyCustomization"/>.
    /// </summary>
    public static void WriteWithSourcePath(string sourceFile, string targetFile, string sourcePath,
                                           Version? pinnedVersion = null, string? channelName = null,
                                           bool? removeMsi = null, InstallCustomization? customization = null)
    {
        var document = XDocument.Load(sourceFile);
        var add = document.Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "Add")
                  ?? throw new InvalidOperationException("Die Konfigurationsdatei enthält kein <Add>-Element.");

        add.SetAttributeValue("SourcePath", sourcePath);

        if (!string.IsNullOrWhiteSpace(channelName))
            add.SetAttributeValue("Channel", channelName);

        if (pinnedVersion is not null)
            add.SetAttributeValue("Version", pinnedVersion.ToString());

        ApplyRemoveMsi(document, removeMsi);
        ApplyCustomization(document, customization);

        var directory = Path.GetDirectoryName(Path.GetFullPath(targetFile));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        document.Save(targetFile);
    }

    /// <summary>
    /// Prueft, ob der in der Datei angegebene Kanal zum Ordner passt.
    /// Ein leeres Attribut gilt als passend - dann wird der Ordner ergaenzt.
    /// </summary>
    public static bool ChannelMatchesFolder(string? declaredChannel, string folderName)
        => string.IsNullOrWhiteSpace(declaredChannel)
           || string.Equals(declaredChannel, folderName, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Schreibt eine Kopie ohne SourcePath. Zusammen mit einem Arbeitsordner,
    /// in dem keine Office-Quelldateien liegen, erzwingt das die Installation
    /// aus dem Internet.
    ///
    /// Der Kanal wird auch hier auf den Ordner gesetzt - ein falscher Kanal in
    /// der Vorlage laesst die Installation genauso scheitern wie offline, nur
    /// dass der Fehler dann erst nach dem Herunterladen kommt.
    /// </summary>
    public static void WriteWithoutSourcePath(string sourceFile, string targetFile,
                                              string? channelName = null, bool? removeMsi = null,
                                              InstallCustomization? customization = null)
    {
        var document = XDocument.Load(sourceFile);
        var add = document.Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "Add")
                  ?? throw new InvalidOperationException("Die Konfigurationsdatei enthält kein <Add>-Element.");

        add.Attribute("SourcePath")?.Remove();

        if (!string.IsNullOrWhiteSpace(channelName))
            add.SetAttributeValue("Channel", channelName);

        ApplyRemoveMsi(document, removeMsi);
        ApplyCustomization(document, customization);

        var directory = Path.GetDirectoryName(Path.GetFullPath(targetFile));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        document.Save(targetFile);
    }

    /// <summary>
    /// Setzt oder entfernt &lt;RemoveMSI/&gt; in einer Kopie der Konfiguration.
    ///
    ///   null  - die Vorlage bleibt, wie sie ist (der Normalfall)
    ///   true  - RemoveMSI wird ergaenzt, falls es fehlt: MSI-Office soll weg
    ///   false - RemoveMSI wird entfernt: Wer beim Rueckfragen "Behalten"
    ///           gewaehlt hat, dem darf das Deployment Tool sein MSI-Office
    ///           nicht trotzdem abraeumen, nur weil die Vorlage es so vorsieht.
    /// </summary>
    public static void ApplyRemoveMsi(XDocument document, bool? removeMsi)
    {
        if (removeMsi is null || document.Root is null) return;

        var existing = document.Root.Elements().Where(e => e.Name.LocalName == "RemoveMSI").ToList();

        if (removeMsi == false)
        {
            existing.ForEach(e => e.Remove());
            return;
        }

        if (existing.Count > 0) return;

        // Direkt hinter <Add> - dort steht es auch in den Vorlagen des Pakets.
        var add = document.Root.Elements().FirstOrDefault(e => e.Name.LocalName == "Add");
        var element = new XElement(document.Root.Name.Namespace + "RemoveMSI");
        if (add is not null) add.AddAfterSelf(element);
        else document.Root.Add(element);
    }

    /// <summary>Kennung des Zusatzprodukts fuer Korrekturhilfen.</summary>
    public const string ProofingToolsId = "ProofingTools";

    /// <summary>
    /// Uebertraegt die Auswahl aus der Oberflaeche in eine Kopie der Vorlage.
    /// null oder leer laesst die Vorlage, wie sie ist.
    /// </summary>
    public static void ApplyCustomization(XDocument document, InstallCustomization? customization)
    {
        if (customization is null || customization.IsEmpty) return;

        ApplyLanguages(document, customization.Languages, customization.ProofingLanguages);
        if (customization.ExcludedApps is { Count: > 0 } apps) ApplyExcludedApps(document, apps);
    }

    /// <summary>
    /// Ergaenzt &lt;ExcludeApp&gt; in allen Office-Produkten der Kopie.
    ///
    /// Nur ergaenzen, nie entfernen: Was die Vorlage schon weglaesst, bleibt
    /// weggelassen. Sprach- und Korrekturhilfen-Pakete bekommen nichts - sie
    /// enthalten keine Programme.
    /// </summary>
    public static void ApplyExcludedApps(XDocument document, IEnumerable<string> appIds)
    {
        var add = AddOf(document);
        if (add is null) return;

        var ids = Clean(appIds);
        foreach (var product in MainProducts(add))
        {
            var present = new HashSet<string>(
                product.Elements().Where(e => e.Name.LocalName == "ExcludeApp")
                       .Select(e => (string?)e.Attribute("ID") ?? ""),
                StringComparer.OrdinalIgnoreCase);

            foreach (var id in ids.Where(present.Add))
                product.Add(new XElement(add.Name.Namespace + "ExcludeApp", new XAttribute("ID", id)));
        }
    }

    /// <summary>
    /// Setzt die Sprachen der Kopie.
    ///
    /// <paramref name="languages"/> ersetzt die &lt;Language&gt; aller
    /// Office-Produkte; die erste ist die Hauptsprache. null oder leer laesst
    /// sie, wie sie sind.
    ///
    /// <paramref name="proofing"/> sind Korrekturhilfen (Rechtschreibung,
    /// Grammatik, Silbentrennung) ohne die ganze Oberflaeche. Microsoft liefert
    /// sie als eigenes Produkt "ProofingTools" - das wird ergaenzt. Sprachen,
    /// die ohnehin ganz installiert werden, fallen heraus: Sie bringen ihre
    /// Korrekturhilfen schon mit.
    /// </summary>
    public static void ApplyLanguages(XDocument document, IEnumerable<string>? languages,
                                      IEnumerable<string>? proofing)
    {
        var add = AddOf(document);
        if (add is null) return;

        var ns = add.Name.Namespace;
        var main = MainProducts(add).ToList();

        var wanted = Clean(languages);
        if (wanted.Count > 0)
        {
            foreach (var product in main)
            {
                product.Elements().Where(e => e.Name.LocalName == "Language").Remove();
                // Vorne, wie in den Vorlagen - vor den ExcludeApp-Eintraegen.
                product.AddFirst(wanted.Select(c => new XElement(ns + "Language", new XAttribute("ID", c))));
            }
        }

        var office = new HashSet<string>(
            main.SelectMany(p => p.Elements().Where(e => e.Name.LocalName == "Language"))
                .Select(e => (string?)e.Attribute("ID") ?? ""),
            StringComparer.OrdinalIgnoreCase);

        var tools = Clean(proofing).Where(c => !office.Contains(c)).ToList();
        if (tools.Count == 0) return;

        var proofingProduct = add.Elements().FirstOrDefault(e =>
                                  e.Name.LocalName == "Product" &&
                                  string.Equals((string?)e.Attribute("ID"), ProofingToolsId, StringComparison.OrdinalIgnoreCase));
        if (proofingProduct is null)
        {
            proofingProduct = new XElement(ns + "Product", new XAttribute("ID", ProofingToolsId));
            add.Add(proofingProduct);
        }

        var present = new HashSet<string>(
            proofingProduct.Elements().Where(e => e.Name.LocalName == "Language")
                           .Select(e => (string?)e.Attribute("ID") ?? ""),
            StringComparer.OrdinalIgnoreCase);

        foreach (var culture in tools.Where(present.Add))
            proofingProduct.Add(new XElement(ns + "Language", new XAttribute("ID", culture)));
    }

    /// <summary>Die Sprachen des ersten Office-Produkts einer Datei (leer, wenn nicht lesbar).</summary>
    public static IReadOnlyList<string> ReadLanguages(string file)
    {
        try
        {
            var add = AddOf(XDocument.Load(file));
            var product = add is null ? null : MainProducts(add).FirstOrDefault();
            return product?.Elements().Where(e => e.Name.LocalName == "Language")
                           .Select(e => ((string?)e.Attribute("ID") ?? "").Trim())
                           .Where(c => c.Length > 0)
                           .ToList()
                   ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }

    private static XElement? AddOf(XDocument document)
        => document.Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "Add");

    /// <summary>Alle Produkte mit Programmen - ohne Sprach- und Korrekturhilfen-Pakete.</summary>
    private static IEnumerable<XElement> MainProducts(XElement add)
        => add.Elements().Where(e =>
        {
            if (e.Name.LocalName != "Product") return false;
            var id = (string?)e.Attribute("ID") ?? "";
            return !string.Equals(id, ProofingToolsId, StringComparison.OrdinalIgnoreCase)
                   && !string.Equals(id, "LanguagePack", StringComparison.OrdinalIgnoreCase);
        });

    /// <summary>Getrimmt, ohne Leere und Doppelte, Reihenfolge bleibt.</summary>
    private static List<string> Clean(IEnumerable<string>? values)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return (values ?? Enumerable.Empty<string>())
               .Select(v => (v ?? "").Trim())
               .Where(v => v.Length > 0 && seen.Add(v))
               .ToList();
    }

    /// <summary>
    /// Schreibt eine Konfiguration, die ALLE Click-to-Run-Produkte entfernt.
    ///
    /// Gezielter geht es nicht, und es muss auch nicht: Alle
    /// Click-to-Run-Produkte teilen sich eine Installation. Passt deren
    /// Architektur oder Kanal nicht, passt es fuer jedes Produkt darin nicht.
    ///
    /// Display Level="Full" zeigt das Fenster von Microsoft - wie beim
    /// Installieren. FORCEAPPSHUTDOWN schliesst offene Office-Programme, statt
    /// den Vorgang an ihnen scheitern zu lassen.
    /// </summary>
    public static void WriteRemoveAllConfig(string targetFile)
    {
        var document = new XDocument(
            new XElement("Configuration",
                new XElement("Remove", new XAttribute("All", "TRUE")),
                new XElement("Property", new XAttribute("Name", "FORCEAPPSHUTDOWN"), new XAttribute("Value", "TRUE")),
                new XElement("Display", new XAttribute("Level", "Full"), new XAttribute("AcceptEULA", "TRUE"))));

        var directory = Path.GetDirectoryName(Path.GetFullPath(targetFile));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        document.Save(targetFile);
    }

    /// <summary>
    /// Baut aus mehreren Konfigurationsdateien einer Installationsbasis EINE
    /// Datei zum Herunterladen. Das Deployment Tool erlaubt mehrere
    /// &lt;Product&gt;-Eintraege in einem &lt;Add&gt; - damit genuegt ein einziger
    /// Durchlauf je Basis statt einem je Produkt.
    ///
    /// Die Datei enthaelt bewusst nur &lt;Add&gt;: Angaben wie RemoveMSI, Display
    /// oder AppSettings betreffen die Installation und haben beim Herunterladen
    /// nichts zu suchen.
    ///
    /// Gewaehlte Sprachen und Korrekturhilfen (<paramref name="languages"/>)
    /// werden dagegen mitgeladen - sonst fehlen sie spaeter offline.
    /// Die Rueckgabe zaehlt nur die Office-Produkte, nicht "ProofingTools".
    /// </summary>
    public static int WriteMergedDownloadConfig(
        IEnumerable<string> sourceFiles, string targetFile, string sourcePath,
        int clientEdition, string? channelName, InstallCustomization? languages = null)
    {
        var add = new XElement("Add",
            new XAttribute("OfficeClientEdition", clientEdition.ToString()),
            new XAttribute("SourcePath", sourcePath));

        // Der Ordnername IST der Kanal - damit ist die Datei eindeutig, auch
        // wenn eine der Vorlagen kein Channel-Attribut hatte.
        if (!string.IsNullOrWhiteSpace(channelName))
            add.Add(new XAttribute("Channel", channelName));

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var count = 0;

        foreach (var file in sourceFiles)
        {
            try
            {
                var document = XDocument.Load(file);
                var products = document.Root?
                    .Elements().FirstOrDefault(e => e.Name.LocalName == "Add")?
                    .Elements().Where(e => e.Name.LocalName == "Product");

                foreach (var product in products ?? Enumerable.Empty<XElement>())
                {
                    var id = (string?)product.Attribute("ID");
                    if (string.IsNullOrWhiteSpace(id) || !seen.Add(id)) continue;

                    add.Add(new XElement(product));
                    count++;
                }
            }
            catch
            {
                // Eine unlesbare Datei darf die uebrigen nicht mitreissen.
            }
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(targetFile));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        var merged = new XDocument(new XElement("Configuration", add));
        if (count > 0 && languages is not null)
            ApplyLanguages(merged, languages.Languages, languages.ProofingLanguages);
        merged.Save(targetFile);
        return count;
    }
}
