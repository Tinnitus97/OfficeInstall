# Changelog

Alle nennenswerten Änderungen an diesem Projekt werden hier dokumentiert.

Diese Datei steckt in der EXE: Beim ersten Start nach einem Update zeigt
OfficeInstall, was neu ist – auf Englisch aus `CHANGELOG.en.md`. Jede neue
Version braucht dort ihren Abschnitt mit gleich vielen Punkten, sonst schlagen
die Prüfungen fehl. Was nur den Bau betrifft, gehört unter `### Intern`.

## [Unveröffentlicht]

### Intern

- Grafik-DLLs werden wie bei .NET selbst ohne Fehlerfenster von Windows
  geladen. Ließe sich eine nicht laden, wartete sonst erst ein Fenster
  „Ungültiges Bild“ auf OK; jetzt kommt gleich die eigene Meldung.

## [1.6.1] – 2026-12-29

### Neu

- **Startet schneller, und die EXE ist etwa halb so groß.** OfficeInstall wird
  jetzt vorab komplett in Maschinencode übersetzt (Native AOT) – wie der
  COMPULAN Skript-Launcher, dort 0,4 statt 1,8 s bis zum Fenster. Es bleibt
  bei einer EXE ohne Installation.
- **Was ist neu?** Beim ersten Start nach einem Update zeigt OfficeInstall
  einmal, was sich geändert hat – bei übersprungenen Versionen alles seither.
  An anderen PCs und bei späteren Starts kommt der Hinweis nicht.
- Ist OfficeInstall auf Englisch eingestellt, erscheinen die Neuerungen auf
  Englisch.

### Sicherheit

- **Eine fremde DLL neben der EXE wird nicht mehr geladen.** Lag eine Datei
  wie `libSkiaSharp.dll` im Ordner von OfficeInstall, nahm Windows sie statt
  der eingebauten – OfficeInstall stürzte ab oder hätte ihren Code mit
  Administratorrechten ausgeführt. Jetzt gelten nur die geprüften, eingebauten
  Grafik-DLLs.

### Intern

- `Bauart.targets`: `-p:Bauart=aot` oder `selfcontained` (gekürzt und
  vorübersetzt, ohne C++-Werkzeuge). Die Grafik-DLLs von Avalonia werden
  gepackt eingebettet, `Services/NativeDlls.cs` legt sie geprüft in den
  Temp-Ordner. `build.ps1 -Mode auto` (Standard) wählt selbst.
- `tests/Starttest.ps1` startet die fertige EXE; `build.yml` und
  `release.yml` rufen ihn auf. Beide verlangen außerdem einen
  Changelog-Abschnitt zur Nummer – er ist der Text der Neuerungen.
- JSON und COM über Reflection sind gesperrt, damit mit Native AOT
  Unverträgliches schon beim Bauen auffällt.
- Die englischen Neuerungen stehen in `CHANGELOG.en.md` (eingebettet mit
  `WithCulture="false"`, sonst landete es wegen des `.en` in einer
  Satelliten-DLL – mit Native AOT wäre es dann ganz weg). Die Prüfungen
  verlangen jede Version ab der ersten englischen in beiden Dateien mit gleich
  vielen Punkten, `release.yml` beide Abschnitte.
- `Services/NativeDlls.cs` lenkt die DllImports von SkiaSharp, HarfBuzzSharp
  und Avalonia.Win32 auf die geprüften, schon geladenen DLLs
  (`NativeLibrary.SetDllImportResolver`) – sonst sucht .NET zuerst im Ordner
  der EXE. `tests/Starttest.ps1` legt dafür eine fremde `libSkiaSharp.dll`
  daneben. `IlcTreatWarningsAsErrors`: Eine AOT-Warnung bricht den Bau ab,
  statt erst beim Start aufzufallen.

## [1.6.0] – 2026-12-23

Wünsche aus dem Forum: Programme und Sprachen wählen, ohne XML-Dateien zu
kopieren, und eine verständlichere Kopfzeile.

### Neu

- **Programme wählen.** Neben der Suche sitzt **Programme: alle**. Ein Klick
  öffnet die Auswahl Word, Excel, PowerPoint, Outlook (klassisch), Outlook
  (neu), OneNote, Access, Publisher, Teams und OneDrive, dazu die Schnellwahl
  **Nur Word, Excel, PowerPoint** und **Alle**. Abgewählte Programme werden als
  `<ExcludeApp>` in die Kopie der Vorlage geschrieben – zusätzlich zu dem, was
  die Vorlage ohnehin weglässt (Skype for Business bleibt also weg).
  Mindestens ein Programm bleibt gewählt.
- **Sprachen und Korrekturhilfen wählen.** **Sprache: Deutsch** öffnet die
  Auswahl der Office-Sprachen (ganze Oberfläche) und, getrennt davon, *nur
  Korrekturhilfen* (Rechtschreibung, Grammatik, Silbentrennung) – zur Wahl
  stehen 13 Sprachen. Die zuerst gewählte Office-Sprache ist die Hauptsprache.
  Korrekturhilfen kommen als eigenes Produkt `ProofingTools` in die Kopie; für
  eine ganz gewählte Sprache sind sie ausgegraut, weil sie dort schon dabei
  sind. **Wie Vorlage** stellt alles zurück.
- **Gewählte Sprachen werden mit heruntergeladen** – bei **Offline laden /
  erneuern** am Eintrag ebenso wie bei **Alle Offline-Bestände …**. Die
  Sprachen der Vorlagen kommen dabei immer mit, damit der Bestand für normale
  Installationen brauchbar bleibt. Die Rückfrage nennt die Sprachen, und die
  Nachprüfung nach dem Download meldet, wenn Sprachdateien fehlen.
- **Fehlen gewählte Sprachen im Offline-Bestand**, installiert *Automatisch*
  online und sagt im Protokoll, warum. Im Modus *Offline* gibt es vor dem Start
  eine klare Meldung statt eines Abbruchs mitten im Fenster von Microsoft (die
  Vorlagen setzen `AllowCdnFallback="FALSE"`). Erkannt wird das an den
  Sprachdateien im Versionsordner (`stream.x64.de-de.dat`, `i641031.cab`).
- Beide Knöpfe werden blau umrandet, sobald die Auswahl von der Vorlage
  abweicht; das Protokoll nennt bei jeder Installation die weggelassenen
  Programme, die Sprachen und die Korrekturhilfen.

Beides gilt nur für Installationen aus dem geöffneten Fenster. Die
XML-Dateien im Paket werden nie verändert – ein Vorlagen-Update kann also
nichts überschreiben, und beim nächsten Start gilt wieder die Vorlage.

### Geändert

- **„Paketstand“ heißt jetzt „Vorlagen-Stand“.** Die Zahl in der Kopfzeile
  wurde für die Office-Version gehalten; sie ist aber nur die Ausgabe der
  XML-Vorlagen aus `Versionscheck\Version.txt`. Ein Tooltip erklärt das.
- **Betas.** Der Veröffentlichungs-Workflow nimmt jetzt auch Nummern wie
  `1.6.0-beta.1` an. Daraus wird eine Vorabveröffentlichung („Pre-release“),
  `update.json` bleibt unangetastet – niemandem wird eine Beta als Update
  angeboten. Das Programm zeigt im Titel „1.6.0 Beta 1“ und bietet später die
  fertige 1.6.0 als Update an.
- Avalonia 12.2.2 (bisher 12.2.0).

## [1.5.1] – 2026-12-02

Ergebnis eines zweiten Funktionstests und Audits von 1.5.0.

### Geändert

- **Aufgeräumte Kopfzeile, Optionen als Knöpfe.** *Nicht kompatibles Office
  automatisch entfernen* und *Nach erfolgreicher Installation schließen* sind
  keine Schalter oben in der Kopfzeile mehr, und *Alten Stand nach dem Update
  löschen* ist kein Häkchen mehr. Alle drei sind jetzt Umschalt-Knöpfe in
  derselben Optik wie **Deployment Tool prüfen** und **Downloadseite** und
  stehen mit ihnen in einer Zeile: **Altes Office entfernen**, **Danach
  schließen**, **Alte Stände löschen** – eingeschaltet blau mit Haken, der volle
  Name steht im Tooltip. Der Stand des Deployment Tools steht dafür rechts
  neben der Modus-Erklärung. Oben stehen nur noch Titel,
  Hell/Dunkel und Sprache. Voreinstellungen unverändert.
- Avalonia 12.2.0 (bisher 12.1.4).
- **Gebaut wird immer mit der neuesten LTS-Version von .NET** – nicht mit der
  neuesten Version überhaupt. Die Workflows holen sich ihr SDK über die gemeinsame
  Aktion `.github/actions/dotnet-lts` aus der Versionsliste von Microsoft, ohne
  feste Nummer. Derzeit ist das .NET 10; das neuere .NET 11 ist eine STS-Version
  mit kurzem Support und wird übersprungen. Die wöchentliche Prüfung
  (`dotnet-version.yml`) misst ebenfalls an der neuesten LTS-Version statt an der
  neuesten stabilen und wird erst rot, wenn eine neue LTS-Version erscheint
  (voraussichtlich .NET 12 im November 2027) und die Projektdateien nachgezogen
  werden müssen.

### Behoben

- **Ein abgebrochener Download galt als „aktueller Stand“.** Das Deployment
  Tool legt den Ordner der neuen Version sofort an; brach der Download ab,
  stand er grün in der Liste, und die Offline-Installation nahm genau diesen
  halben Stand. Jetzt hält ein Merkzettel in `Office\Data` fest, was vor dem
  Download vollständig war — nur das gilt, bis die Nachprüfung bestanden ist.
  Die Zeile zeigt *Download unvollständig* und bietet **Offline fortsetzen** an.
- **Bestand ohne `v32.cab`/`v64.cab` galt als brauchbar.** Er wird jetzt
  übergangen; im Modus *Automatisch* wird dann online installiert.
- **„Fertig!“ allein wegen Rückgabewert 0.** Nach der Installation wird in der
  Registry nachgesehen, ob das Produkt eingetragen ist; sonst bleibt das
  Fenster offen und meldet *Installation nicht bestätigt*. Nach dem Entfernen
  wird geprüft, ob das alte Office wirklich weg ist.
- **Fenster schloss sich mitten in einem Vorgang ohne Rückfrage** — der
  Download lief unsichtbar weiter. Jetzt wird gefragt; *Offen lassen* ist die
  Vorgabe. Ordner beendeter Fenster werden erst nach zwölf Stunden weggeräumt,
  weil das Deployment Tool daraus noch arbeiten kann.
- Nach einem fehlgeschlagenen Download wird die Liste neu eingelesen.
- Neben der Version steht die Größe dieses Stands, nicht mehr die des ganzen
  Ordners (alter plus neuer Stand).
- „Updates verfügbar: …“ über der Liste wechselt mit der Sprache.
- Sammellauf: Das Ergebnis nennt erfolgreich, fehlgeschlagen und nicht mehr
  begonnen getrennt.
- Fortschritt beginnt mit „0 MB“ statt „?“; bei leerem Ordner entfällt die
  Zeile „alles aktuell (0 Bestände)“.
- Fehler beim Laden des Deployment Tools: Die Meldung sagt, was misslungen ist
  und wie es weitergeht, statt nur den Systemtext zu zeigen. Scheitert der
  Start der neuen Fassung beim Programm-Update, erscheint jetzt eine Meldung.
- Dialoge lassen sich mit Enter und Esc bedienen (Enter nie für eine
  zerstörerische Antwort); lange Beschriftungen passen in die Schaltflächen.
- „Medium (.img)“ war abgeschnitten; bei aufgeklappten älteren Fassungen
  bleibt mehr von der Produktliste sichtbar.
- Die Schaltfläche **Offline aktualisieren** war zu schmal, das letzte Wort
  wurde abgeschnitten.
- Im Protokoll stand der Ort der `setup.exe` mit einem überzähligen Punkt
  (`.setup.exe`, `.x64\Current\setup.exe`) statt `.\setup.exe`.

### Sicherheit

- **`setup.exe` wird vor jedem Start geprüft.** Sie startet mit
  Administratorrechten, liegt aber im Paketordner oder als Kopie unter
  `%TEMP%`. Vor jedem Start muss sie gültig von *Microsoft Corporation*
  signiert sein und bleibt von der Prüfung bis nach dem Start gesperrt. Sonst
  erscheint eine Rückfrage mit dem Grund; *Abbrechen* ist die Vorgabe.
- **Programm-Update:** Die Prüfsumme der neuen EXE wird unmittelbar vor dem
  Start ein zweites Mal verglichen, die Datei bleibt bis dahin gesperrt.
- **Browser ohne Administratorrechte.** „Was ist neu?“, die Downloadseite und
  die älteren Fassungen öffneten den Browser bisher aus dem Adminprozess. Jetzt
  geht der Aufruf über die Shell des Benutzers, und geöffnet werden nur noch
  `https`-Adressen (die Adresse hinter „Was ist neu?“ stammt aus `update.json`).
- Beim Aufräumen und Messen wird Ordnerverknüpfungen (Junctions) nicht mehr
  gefolgt.
- Workflows: Bauen und Prüfen laufen nur mit Leserechten; Schreibrechte haben
  allein die beiden Veröffentlichungsaufgaben, die nie gleichzeitig laufen.

### Dokumentation

- README mit aktuellen Bildschirmfotos (Hauptfenster hell und dunkel, erster
  Start, Fortschritt beim Download, Rückfrage bei nicht kompatiblem Office).

---

## [1.5.0] – 2026-11-07

### Hinzugefügt

- **Nur die EXE genügt.** Die Konfigurationsvorlagen aus `package\` stecken
  jetzt in der EXE selbst. Beim ersten Start richtet sich der Ordner von allein
  ein: Vorlagen auspacken (ohne Internet), Deployment Tool von Microsoft holen.
  Ohne Internet bleibt das Deployment Tool als offener Schritt stehen.

  Nicht von selbst in Downloads, auf dem Desktop, in Dokumente und `%TEMP%` —
  dort bleibt die Einrichtungshilfe stehen, **Alles Nötige einrichten** genügt.

  Neue Vorlagen kommen weiterhin über die Veröffentlichung der
  Konfigurationen; der Workflow zieht dabei `package\Versionscheck\Version.txt`
  mit, damit die nächste EXE ihren eingebauten Stand kennt.

- **Protokoll als Datei.** Jede Zeile des Protokolls landet zusätzlich mit
  Uhrzeit in `%LOCALAPPDATA%\OfficeInstall\Protokoll.txt` — schließt sich das
  Fenster nach der Installation von selbst, ist es nicht mehr verloren. Ab
  etwa 1 MB beginnt eine neue Datei, die vorige bleibt als `Protokoll.alt.txt`.

### Sicherheit

- **Programm-Update nur mit Prüfsumme und über https.** Ein Eintrag in
  `update.json` ohne SHA256 oder mit `http://`-Adresse wird nicht mehr
  angeboten; `Update-Url.txt` nimmt nur noch `https://` an. Vorher wurde ohne
  Prüfsumme eingespielt und trotzdem „Prüfsumme stimmt“ gemeldet.
- **Deployment Tool wird vor dem Ausführen geprüft.** Paket und entpackte
  `setup.exe` müssen gültig von *Microsoft Corporation* signiert sein.
  `ODT-Url.txt` nimmt nur noch Adressen unter `https://download.microsoft.com/`
  an.
- **Veröffentlichungs-Workflow:** Eingaben gelangen über Umgebungsvariablen in
  die Skripte statt als Text hineinkopiert zu werden. Die Prüfungen laufen
  jetzt auch vor jeder Veröffentlichung des Programms.

### Behoben

- **Selbstaktualisierung bei Umlauten im Benutzernamen.** Das Austausch-Skript
  war als UTF-8 geschrieben, `cmd.exe` liest aber die OEM-Codepage — aus
  `Jürgen` wurde `J├╝rgen`, das Update kam nie an und das unsichtbare Fenster
  hing an `pause`. Jetzt kopiert sich die neue EXE selbst an die Stelle der
  alten; ein Fehlschlag wird beim nächsten Start gemeldet.
- **Download „erfolgreich“, aber nichts angekommen.** Der Rückgabewert 0 des
  Deployment Tools genügt nicht mehr: Danach muss ein nicht leerer
  Versionsordner samt `v32.cab`/`v64.cab` da sein, nicht älter als online
  gemeldet. Sonst gilt der Download als fehlgeschlagen, und der alte Stand wird
  nicht weggeräumt.
- **Zwei Fenster gleichzeitig.** Beide teilten sich `%TEMP%\OfficeInstall`;
  das eine räumte dem anderen die Konfiguration unter dem laufenden Deployment
  Tool weg. Jetzt hat jedes Fenster seinen eigenen Unterordner.
- **Springende Oberfläche.** Das Suchergebnis steht jetzt kurz („3 von 24“) im
  Suchfeld statt neben der Modus-Erklärung, die dadurch bei jedem Tastendruck
  neu umbrach. Fortschrittsbalken und -text verschieben beim Start eines
  Vorgangs nichts mehr.
- **Erstdownload als „nachgeladen“ gemeldet.** Der Ausgangsstand für die
  Fortschrittsanzeige wird jetzt vor dem Start des Deployment Tools gemessen.
- Untertitel „Paketstand … vom …“ wechselt mit der Sprache; „Paketordner:“
  wird nicht mehr abgeschnitten.
- Sammel-Download: „Stand online unbekannt“ statt „aktuell“, wenn offline;
  Einzahl und Mehrzahl stimmen („1 Installationsbasis“, „1 Produkt“).
- Fehlende Offline-Dateien: Die Meldung verweist auf **Offline laden** statt
  auf einen Kommandozeilenaufruf.
- Abgefangene Fehler schreiben nicht mehr in die Absturzdatei auf dem Desktop,
  sondern ins Protokoll; die Absturzdatei wächst nicht mehr unbegrenzt.
- Netzprüfung: Ist der Windows-Prüfendpunkt im Firmennetz gesperrt, wird
  ersatzweise `https://github.com` gefragt.
- Automatische Einrichtung auch in Unterordnern von `%TEMP%` unterdrückt (EXE
  direkt aus dem ZIP gestartet).
- **Konfigurationen wurden nicht mehr angeboten.** Der Eintrag `configs` in
  `update.json` war seit 1.3.1 leer. Konfigurationen 69 sind wieder eingetragen.
- **Paketordner im Stammverzeichnis (z. B. `E:\` auf einem USB-Stick).** Endete
  der Paketordner auf einen Trenner, wurde beim Einspielen der Vorlagen keine
  einzige Datei geschrieben.

### Entfernt

- Nicht mehr benutzter Code: das Austausch-Skript, zwei Systemhelfer, ein
  Aufräumhelfer, eine CDN-Adresse, zwei Farben, ein Sprach-Ereignis ohne
  Empfänger; vier Lesehilfen, die nur die Prüfungen brauchten, liegen jetzt
  dort. Die Versionsnummer steht nur noch in der `.csproj`.

---

## [1.4.0] – 2026-10-17

### Hinzugefügt

- **Nicht kompatibles Office vor der Installation entfernen.** Vor jeder
  Installation liest der Launcher aus der Registry, welches Office schon auf
  dem Rechner liegt. Als nicht kompatibel gilt MSI-Office 2010 bis 2016 (auch
  Visio und Project) sowie die Click-to-Run-Installation, wenn ihre
  Architektur oder Kanalfamilie nicht passt — etwa ein Microsoft 365 in 32 Bit
  vor einem Office in 64 Bit, oder ein Office aus *Current* vor einer
  Volumenlizenz aus *PerpetualVL2021*.

  Neuer Schalter **Nicht kompatibles Office automatisch entfernen** in der
  Kopfzeile:

  - **Aus:** Wird etwas gefunden, kommt vorher eine Rückfrage mit der Liste —
    *Entfernen*, *Behalten* oder *Abbrechen*.
  - **An:** keine Rückfrage — das Gefundene wird entfernt.

  Der Schalter steht bei jedem Start auf *Aus*.

  Click-to-Run wird in einem eigenen Durchlauf des Deployment Tools vor der
  Installation entfernt; scheitert das, wird nicht installiert. MSI-Office
  entfernt das Deployment Tool beim Installieren über `<RemoveMSI/>` — wer
  *Behalten* wählt, bekommt es aus der Kopie der Konfiguration herausgenommen.

- **Nach erfolgreicher Installation schließen.** Neuer Schalter in der Kopfzeile,
  beim Start immer an und jederzeit abschaltbar. Schlägt die Installation fehl,
  bleibt das Fenster offen.

### Behoben

- **Kein schwarzes Konsolenfenster mehr beim Installieren.** Die `setup.exe`
  ist ein Konsolenprogramm; über die Shell gestartet, öffnete Windows ihr ein
  leeres Konsolenfenster, das während der ganzen Installation stehen blieb.
  Sie läuft jetzt ohne Fenster — wie beim Herunterladen schon bisher. Das
  Fenster von Microsoft mit dem Fortschritt ist davon nicht betroffen.

### Geändert

- **Deployment Tool ohne Rückfragen aktualisieren.** Die Abfrage „Deployment
  Tool holen" sowie die Meldungen „Deployment Tool aktualisiert" und „Bereits
  aktuell" entfallen; Version, Ziele und Ergebnis stehen im Protokoll. Ein
  Fenster gibt es nur noch bei Fehlern — offline, kein Downloadlink oder ein
  gescheiterter Download.

- **Keine Abfrage „Installation starten" mehr.** Der Klick auf *Installieren*
  ist die Bestätigung. Gefragt wird nur noch zu nicht kompatiblem Office, und
  das nur bei ausgeschaltetem Schalter.

- **Avalonia 12.1.4** (bisher 12.1.3) — Avalonia, Avalonia.Desktop,
  Avalonia.Fonts.Inter und Avalonia.Themes.Fluent.

---

## [1.3.2] – 2026-10-11

### Geändert

- **Avalonia 12.1.3** (bisher 12.1.2) — Avalonia, Avalonia.Desktop,
  Avalonia.Fonts.Inter und Avalonia.Themes.Fluent.
- Pakete und GitHub Actions halten sich über Dependabot selbst auf Stand;
  alle Workflows auf denselben, neuesten Stand gezogen.

---

## [1.3.1] – 2026-08-19

### Behoben

- **Absturz beim Abgleich mit GitHub.** Am Ende von `Scan()` stand der Aufruf
  `await CheckOnlineVersions(...)` **hinter** dem `try`/`catch` und war damit
  ungeschützt. Löst eine neue Suche die laufende ab — etwa nach „Alle
  Offline-Bestände aktualisieren" —, bricht die Abfrage von `update.json` mit
  einer `TaskCanceledException` ab. Die flog bis in den Befehl hinauf, und
  `AsyncRelayCommand` warf sie auf dem UI-Faden erneut: Das Programm beendete
  sich. Ein abgelöster Abgleich ist aber der Normalfall, kein Fehler.

  Abgesichert sind jetzt drei Stellen: der Aufruf am Ende von `Scan()`, der
  Nachlauf hinter dem `finally` in `UpdateAllOffline()` (derselbe Fehler) und
  `CheckOwnUpdates()` selbst.

- **„1,7 GB von ca. 1,5 GB · 99 %", bevor irgendetwas geschehen war.** Wird
  eine Basis nur geprüft — die vorliegende Version ist bereits die angebotene —,
  dann liegen im Zielordner schon Gigabyte. Das galt fälschlich als
  Erstdownload, weil nur nach **anderen** Versionsordnern gesucht wurde. Der
  Nenner kam dann aus dem Nachbarordner der anderen Architektur, der kleiner
  ist (x32 1,5 GB gegen x64 1,7 GB) — der Balken stand sofort am Anschlag.

  Jetzt zählt der Zielordner selbst mit: Ist dort schon etwas, gibt es keinen
  Anteil und keine Restzeit.

- **„noch ca. 23 min", obwohl nach Sekunden fertig.** Dieselbe Ursache. Ohne
  Nenner gibt es jetzt auch keine Restzeitschätzung mehr.

### Geändert

- **Angezeigt wird der Zuwachs, nicht der Ordnerinhalt.** Beim Aktualisieren
  steht dort jetzt „820 MB nachgeladen" statt der Gesamtmenge im Ordner — die
  liegt ja schon vorher da. Wird gar nichts nachgeladen, meldet die Zeile
  schlicht „Bestand wird geprüft · seit 12 s" ohne jede Mengenangabe.

---

## [1.3.0] – 2026-08-19

### Hinzugefügt

- **Fortschrittsanzeige beim Herunterladen.** Unter dem Balken stehen die
  Menge im Zielordner, die Geschwindigkeit und — wo sinnvoll — ein Anteil in
  Prozent samt Restzeit.

  Das Deployment Tool liefert diese Angaben **nicht**: `setup.exe /download`
  läuft ohne Fenster, ohne Ausgabe und ohne Rückkanal. Gemessen wird deshalb
  der belegte Platz im Zielordner `…\Office\Data\<Version>`.

  Ein Prozentwert erscheint **nur beim erstmaligen Laden**. Dort wächst der
  Ordner ausschließlich durch das, was aus dem Netz kommt; die
  Vergleichsgröße liefert der gleiche Kanal unter der anderen Architektur
  (`x32\Current` als Maß für `x64\Current`).

  Beim **Aktualisieren** eines vorhandenen Bestandes gibt es bewusst keinen
  Prozentwert. Das Deployment Tool bildet die neue Fassung größtenteils aus
  dem örtlichen Bestand — der Ordner ist in Minuten nahezu voll, während das
  Nachladen und Prüfen noch lange läuft. Angezeigt werden dort nur Menge und
  Tempo, und der Balken läuft durch.

### Geändert

- **Reihenfolge: nach Office-Generation, neueste zuerst.** Microsoft 365,
  dann alles aus 2024, 2021 und 2019.

  Sortiert wurde bisher nach der Installationsbasis und darin alphabetisch —
  dadurch stand das älteste Office oben, und schlimmer: Ein Office 2024 tauchte
  an zwei weit auseinanderliegenden Stellen auf. Die Retail-Fassungen (Home,
  Home und Business) liegen in der Basis *Current*, die Volumenlizenzen
  (Standard, Pro Plus) in *PerpetualVL2024* — zwischen beiden lagen sieben
  Zeilen mit Office 2021 und 2019.

  Jetzt entscheidet zuerst das Erscheinungsjahr, das aus der Produktkennung
  gelesen wird (`HomeBusiness2024Retail` → 2024). Microsoft 365 hat kein Jahr
  im Namen und steht bewusst ganz oben.

  **Innerhalb** einer Generation staffelt die Ausstattung von klein nach groß:
  Home und Student, Home und Business, Pro Plus, Standard. Alphabetisch stünde
  „Home und Business" vor „Home und Student" — also die größere Ausstattung vor
  der kleineren.

  Das Protokoll und die Sammel-Aktualisierung bleiben nach Basis gegliedert —
  dort geht es um Downloads, und die laufen je Basis.

- **Herausgeber-Angaben in der EXE.** `Company`, `Authors` und `Copyright`
  stehen jetzt in den Dateieigenschaften. Smart App Control löst das nicht —
  das verlangt eine Signatur —, aber die Datei ist nicht mehr anonym.

---

## [1.2.1] – 2026-08-16

### Behoben

- **„Alles Nötige einrichten" erledigte immer nur einen Schritt.** Beide
  Vorgänge beginnen mit einer Sperre gegen Doppelklicks
  (`if (!UiEnabled) return;`). Im Sammelbetrieb schaltet der erste Vorgang die
  Bedienung ab — der zweite lief damit in genau diese Sperre und brach wortlos
  ab, ohne eine einzige Zeile im Protokoll.

  Während der Sammeleinrichtung gilt die Sperre jetzt nicht. Zusätzlich schreibt
  der Knopf mit, was er tut und **warum er etwas auslässt**:

  ```
  Einrichtung: die fehlenden Schritte werden nacheinander erledigt.
    Schritt 1 übersprungen - die Vorlagen sind bereits vorhanden.
    Schritt 2 übersprungen - setup.exe 16.0.20228.20124 ist bereits vorhanden.
  Einrichtung abgeschlossen - die Installationen stehen jetzt in der Liste.
  ```

  Fehlt danach noch etwas, steht das ebenfalls da (`[!] Es fehlt weiterhin: …`)
  — vorher war der einzige Hinweis eine unverändert leere Liste.

- Ist zu den Konfigurationsdateien **noch keine Veröffentlichung hinterlegt**,
  wird Schritt 1 nicht mehr stillschweigend übergangen, sondern mit Begründung
  im Protokoll vermerkt.

## [1.2.0] – 2026-08-16

### Neu

- **Einrichtungshilfe beim ersten Start.** Wer die EXE frisch herunterlädt, hat
  weder Konfigurationsdateien noch das Deployment Tool. Bisher stand dann eine
  leere Liste da und im Protokoll „Keine Konfigurationsdateien gefunden" — ohne
  einen Hinweis, was jetzt zu tun ist.

  An die Stelle der leeren Liste tritt jetzt **Erste Schritte** mit drei
  nummerierten Punkten, jeder mit eigener Schaltfläche:

  | | Schritt | Was passiert |
  | --- | --- | --- |
  | 1 | Konfigurationsdateien | Holt die Vorlagen aus der Veröffentlichung (wenige KB) |
  | 2 | Office Deployment Tool | Holt `setup.exe` vom Microsoft Download Center |
  | 3 | Offline-Bestand *(kann warten)* | Mehrere GB, nur für Installationen ohne Internet |

  Erledigte Schritte bekommen ein grünes Häkchen statt der Nummer. Sind 1 und 2
  erledigt, verschwindet die Anleitung von selbst und die Produktliste erscheint.
  Ein Knopf **Alles Nötige einrichten** erledigt 1 und 2 der Reihe nach.

  Schritt 3 lässt sich erst anklicken, wenn die ersten beiden stehen — ohne
  Vorlagen und ohne `setup.exe` gäbe es nichts herunterzuladen.

- **Keine Sackgasse ohne Veröffentlichung.** Ist zu den Konfigurationsdateien
  noch nichts hinterlegt, wird Schritt 1 nicht einfach grau: Die Schaltfläche
  heißt dann *Seite öffnen* und führt zur Übersicht der Veröffentlichungen.

- **Hinweis bei einem flüchtigen Ordner.** Liegt die EXE in *Downloads*, auf dem
  *Desktop*, unter *Dokumente* oder in `%TEMP%`, erscheint ein Hinweis: Dorthin
  gehört kein Paketordner, denn Vorlagen und Offline-Bestand landen daneben.

- **Statt leerer Fläche ein Satz.** Findet die Suche nichts, steht dort jetzt
  „Kein Treffer für …" — und wenn für die gewählte Architektur nichts vorliegt,
  der Hinweis, oben auf die andere umzuschalten.

## [1.1.1] – 2026-08-16

### Behoben

- **Der Build im Repository scheiterte mit CS0017** („Program has more than one
  entry point defined"). Ursache: Die Projektdatei liegt im Wurzelverzeichnis
  und das .NET SDK sammelt von sich aus *jede* `.cs`-Datei darunter ein — also
  auch `tests\OfficeTests\Program.cs`. Zwei `Main`-Methoden in einem Projekt,
  und der Build bricht ab.

  Die Projektdatei nimmt `tests\`, `publish\` und `tools\` jetzt ausdrücklich
  heraus. Ohne Repository ändert das nichts — dann gibt es diese Ordner nicht.

## [1.1.0] – 2026-08-16

### Neu

- **Selbstaktualisierung über GitHub.** Beim Start fragt das Programm eine
  einzige Datei ab:

  ```
  https://raw.githubusercontent.com/Tinnitus97/OfficeInstall/main/update.json
  ```

  Darin stehen zwei getrennte Stände — das **Programm** und die
  **Konfigurationsdateien**. Gibt es etwas Neueres, erscheint über der
  Produktliste ein Streifen mit den passenden Schaltflächen; gibt es nichts,
  kostet das keinen Pixel.

  Bewusst **nicht** über `api.github.com`: Die Schnittstelle erlaubt ohne
  Anmeldung nur 60 Abrufe je Stunde und IP-Adresse — in einer Firma sitzen alle
  Rechner hinter derselben Adresse. Ein Zugangstoken hätte in einer verteilten
  EXE ohnehin nichts zu suchen. `raw.githubusercontent.com` wird über ein
  Auslieferungsnetz bereitgestellt und kennt diese Grenze nicht.

  Eine abweichende Adresse lässt sich in `Versionscheck\Update-Url.txt`
  hinterlegen — für ein internes Spiegelverzeichnis.

- **Programm aktualisieren.** Lädt die neue EXE, prüft ihre SHA256-Summe gegen
  die Angabe in `update.json` und tauscht sie aus. Weil eine laufende EXE sich
  nicht selbst überschreiben kann, erledigt das ein kleines Skript, das auf das
  Ende des Vorgangs wartet und danach neu startet. Es liegt in einem **eigenen**
  Ordner (`%TEMP%\OfficeInstall-Update`) — der Arbeitsordner
  `%TEMP%\OfficeInstall` wird beim Beenden geleert, also genau währenddessen.

  Schlägt das Ersetzen fehl (fehlende Rechte, oder das Programm läuft an einem
  anderen Arbeitsplatz aus demselben Ordner), bleibt ein Fenster mit dem Grund
  und dem Pfad zur neuen Fassung stehen.

- **Konfigurationen einspielen.** Lädt `configs.zip`, prüft die Summe und
  schreibt die XML-Dateien in den Paketordner. Übernommen wird ausschließlich,
  was unter `x32\` oder `x64\` liegt, genau eine Ebene tief und auf `.xml`
  endet — dazu `Versionscheck\Version.txt`. Alles andere im Archiv wird
  übergangen; Einträge, die aus dem Paketordner herausführen würden, ebenso.
  **Gelöscht wird nichts**, der Offline-Bestand bleibt unangetastet.

  Danach wird der Paketordner neu eingelesen, die Liste ist sofort aktuell.

- Heruntergeladen und ersetzt wird **nichts ohne Rückfrage**. Beide Vorgänge
  fragen vorher mit Versionsnummer und Zielpfad nach.

## [1.0.0] – 2026-08-16 · Erste Veröffentlichung

Native Ablösung der `start.bat`: C# / .NET 10 mit Avalonia, als eine EXE ohne
Installation und ohne Abhängigkeiten.

### Was das Programm kann

- **Liest den Paketordner aus** statt fest verdrahteter Menüeinträge. Angeboten
  wird genau das, wofür eine Konfigurationsdatei vorhanden ist; Produktnamen
  kommen aus der XML und werden in Klartext übersetzt.
- **Vier Installationsbasen bleiben strikt getrennt** — Current,
  PerpetualVL2019, PerpetualVL2021, PerpetualVL2024, jeweils für 32 und 64 Bit.
- **Drei Modi:** Automatisch, Online, Offline. Offline-Quelldateien werden
  selbstständig erkannt, mit Version und Größe an der jeweiligen Zeile.
- **Echte Offline-Installation:** `SourcePath` *und* die vorliegende Version
  werden festgeschrieben, der Kanal kommt aus dem Ordner. Ohne beides holt sich
  das Deployment Tool den aktuellen Build aus dem Internet.
- **Abgleich mit Microsoft** über die offizielle Versionsübersicht, mit
  vorgeschalteter Netzprüfung. Gemeldet wird nur ein neuerer Stand oder ein
  Fehler.
- **Offline-Bestand anlegen und nachziehen** — einzeln oder für alle Basen in
  einem Durchlauf je Basis, auf Wunsch mit Entfernen des alten Standes.
- **Deployment Tool holen und aktuell halten** aus dem Microsoft Download
  Center, inklusive Verteilung der `setup.exe` an alle Stellen im Paket.
- **Suchfeld** über der Produktliste; **Office 2013 und 2016** als eigener,
  zugeklappter Bereich mit Download über den Standardbrowser.
- **Deutsch und Englisch**, heller und dunkler Modus, ausführliches Protokoll.
- Der Arbeitsordner unter `%TEMP%` wird nach jedem Vorgang, beim Beenden und
  beim Start wieder geleert.

---

## Entwicklungsstände bis zur ersten Veröffentlichung

Die folgenden Nummern waren interne Zwischenstände während der Entwicklung und
wurden nicht ausgeliefert. Sie bleiben hier stehen, weil in den Einträgen steht,
*warum* etwas so gelöst ist — das ist beim späteren Nachlesen mehr wert als eine
saubere Zählung.

### Stand 1.9.0 – 2026-08-16

#### Behoben

- **„This product can't be installed on the selected update channel."** Office
  2019 Standard ließ sich nicht installieren. Der Setup-Log von Microsoft nennt
  den Grund unmissverständlich:

  ```
  ConfigFile::ParseAttribute: Value of SourcePath: …\x64\PerpetualVL2019
  ConfigFile::ParseAttribute: Value of Version:    16.0.10417.20197
  ConfigFile::ParseAttribute: Value of Channel:    PerpetualVL2021   ← falsch
  …
  ChannelCompute::GetSelectedChannel: Set incoming channel by admin/PB is not
  compatible with incoming set of skus {'Incoming Channel':'PerpetualVL2021'}
  ```

  In `x64\PerpetualVL2019\configuration_Standard_2019.xml` steht
  `Channel="PerpetualVL2021"`. Ein Volumenlizenz-Produkt von 2019 lässt sich auf
  dem 2021er-Kanal nicht installieren — das Deployment Tool bricht ab, noch
  bevor es die Quelldateien anfasst.

  Bisher wurde ein in der Vorlage vorhandener Kanal unangetastet gelassen. Jetzt
  gilt: **Der Ordner bestimmt die Installationsbasis, nicht die Vorlage.** Beim
  Installieren (offline wie online) und beim Herunterladen wird der Kanal des
  Ordners eingetragen. Das betrifft nur die Arbeitskopie unter `%TEMP%`; die
  Datei im Paketordner bleibt unverändert.

  Weicht die Vorlage ab, steht es zweimal im Protokoll — beim Durchsuchen mit
  Dateinamen, damit sich die Vorlage berichtigen lässt, und direkt vor dem
  Start:

  ```
  [!] configuration_Standard_2019.xml: Channel="PerpetualVL2021" passt nicht
      zum Ordner PerpetualVL2019 - es gilt der Ordner
  ```

  **Zum Nachziehen:** Die Datei im Paket sollte trotzdem berichtigt werden —
  sonst lädt jedes andere Werkzeug, das sie benutzt, weiterhin den falschen
  Kanal.

### Stand 1.8.4 – 2026-08-16

#### Geändert

- **Die Modus-Zeile bricht jetzt an der richtigen Stelle um.** Der zweite Satz
  („Sollten diese nicht verfügbar sein…") beginnt in einer eigenen Zeile statt
  irgendwo im ersten Satz umzubrechen — bisher hing die Stelle von der
  Fensterbreite ab.
- **Das Protokoll steht auf einem festen Raster.** Die Namen der
  Installationsbasen werden auf gleiche Breite gebracht; Anzahl, Version und
  Größe stehen dadurch untereinander statt versetzt:

  ```
    x32\Current          8 XML · 16.0.20228.20190 · 2,5 GB
    x32\PerpetualVL2019  2 XML · 16.0.10417.20197 · 1,5 GB
    x64\Current          8 XML · 16.0.20228.20190 · 3,2 GB
    Deployment Tool      16.0.20228.20124 · .\setup.exe
  ```

  Die Zeile zum Deployment Tool und die Meldung über eine Basis ohne XML-Datei
  liegen jetzt auf demselben Raster — vorher standen sie für sich.

### Stand 1.8.3 – 2026-08-16

#### Behoben

- **`%TEMP%\OfficeInstall` bleibt nicht mehr liegen.** Der Ordner enthält
  ausschließlich Kopien, die während eines Vorgangs gebraucht werden: die
  angepassten Konfigurationsdateien, bei der Online-Installation eine Kopie der
  `setup.exe` und beim Aktualisieren des Deployment Tools dessen
  Selbstentpacker. Bisher blieb das alles nach getaner Arbeit stehen.

  Aufgeräumt wird jetzt an vier Stellen:

  - **nach jedem abgeschlossenen Vorgang** — Installation, Offline-Download,
    Sammel-Update und Deployment-Tool-Update, jeweils erst nachdem das
    Deployment Tool sich beendet hat;
  - **beim Beenden** — egal ob über die Schaltfläche, das Kreuz in der
    Titelleiste oder Alt+F4;
  - **beim Start**, damit Reste eines Absturzes verschwinden — allerdings nur,
    wenn das Programm nicht gerade ein zweites Mal läuft, sonst würde man einer
    parallelen Sitzung die Arbeitsdateien wegräumen;
  - **nicht** beim Schließen während eines laufenden Vorgangs — dann arbeitet
    `setup.exe` noch mit der Konfigurationsdatei aus diesem Ordner. Der Rest
    verschwindet beim nächsten Start.

  Gelöscht wird über denselben Weg wie beim Offline-Bestand: Schreibschutz,
  Versteckt- und System-Kennzeichen werden vorher zurückgesetzt und es wird
  dreimal nachgefasst — der Selbstentpacker des Deployment Tools legt Dateien
  schreibgeschützt ab. Im Protokoll steht davon nur etwas, wenn es fehlschlägt
  oder mindestens ein Megabyte frei wird.

### Stand 1.8.2 – 2026-08-16

#### Geändert

- **Das Protokoll ist noch einmal kürzer.** Aus 13 Zeilen (von denen die Hälfte
  in der schmalen Spalte umbrach, also rund 19 Bildschirmzeilen) werden 11, von
  denen keine mehr umbricht:

  - Die Ankündigung *„Der Paketordner wird nach Installationsbasen
    durchsucht…"* ist weg — die nächste Zeile nennt den Ordner ohnehin.
  - Die Zeilen je Installationsbasis sind gestrafft:
    `[+] x64\Current: 8 Konfiguration(en), Offline 16.0.20228.20190 (3,2 GB)`
    wird zu `x64\Current: 8 XML · 16.0.20228.20190 · 3,2 GB`.
  - Beim Deployment Tool steht der Pfad relativ zum Paketordner
    (`.\setup.exe` statt der vollständigen Angabe).
  - Die Ankündigung *„Prüfe, ob online…"* entfällt; protokolliert wird erst das
    Ergebnis — bei sauberem Stand die eine Zeile
    `Abgleich mit Microsoft: alles aktuell (8 Bestände).`
- **Die Modus-Zeile im Automatikbetrieb ist wieder ausführlich** formuliert:
  „Das Programm greift zunächst auf die lokalen Installationsdaten zu. Sollten
  diese nicht verfügbar sein, werden sie aus dem Internet heruntergeladen."
  Damit der Satz vollständig sichtbar bleibt, darf diese Zeile jetzt umbrechen
  statt abgeschnitten zu werden.

### Stand 1.8.1 – 2026-08-16

#### Geändert

- **Der Versionscheck meldet nur noch, was wichtig ist.** Bisher stand im
  Protokoll je Installationsbasis und Architektur eine Zeile
  `[+] Current (64 Bit): online 16.0.20228.20190` — bei acht Beständen also acht
  Zeilen, die nichts aussagen. Gemeldet wird jetzt nur noch ein **neuerer Stand**
  oder ein **Fehler**; ist alles in Ordnung, bleibt es bei einer einzigen Zeile
  `Alles auf dem neuesten Stand (8 Bestände geprüft).`
- **Die dauerhafte Trefferzahl ist weg.** `14 Installation(en) für 64 Bit
  gefunden.` stand immer da, sagte aber nichts, was die Liste darunter nicht
  selbst zeigt. Übrig bleibt die Rückmeldung während einer **Suche**
  (`3 von 14 passen zu "2021".`) — sie erscheint nur, solange etwas im Suchfeld
  steht.
- **Die Modus-Zeile ist kürzer und klarer formuliert:**

  | Modus | vorher | jetzt |
  | --- | --- | --- |
  | Automatisch | Offline-Dateien werden bevorzugt; fehlen sie, wird aus dem Internet installiert. | Erst aus dem Paketordner, sonst aus dem Internet. |
  | Online | Es wird immer aus dem Internet installiert, auch wenn Offline-Dateien vorliegen. | Immer aus dem Internet - vorliegende Dateien bleiben unberührt. |
  | Offline | Es wird nur aus vorliegenden Offline-Dateien installiert. Ohne Dateien nicht möglich. | Nur aus dem Paketordner - ohne vorliegende Dateien wird abgebrochen. |

### Stand 1.8.0 – 2026-08-16

#### Geändert

- **Eigenes Logo.** `Assets\app.ico` zeigt jetzt einen hochovalen Ring — das „O"
  von Office — mit Download-Pfeil, in Office-Orangerot auf dunklem Grund.
  Enthalten sind zehn Größen von 16 bis 256 Pixel; die Größen bis 32 Pixel sind
  eine eigene, kräftigere Zeichnung mit dickerem Ring, damit in der Taskleiste
  noch etwas zu erkennen ist. Das bisherige Symbol liegt unverändert als
  `Assets\app-bisher.ico` daneben — Umbenennen genügt, um zurückzuwechseln.

#### Neu

- **Office 2013 und 2016 als eigener Bereich** unter der Produktliste, zugeklappt
  — im Normalbetrieb kostet er genau eine Zeile Platz. Acht Einträge: beide
  Jahrgänge, je Home & Student, Home & Business, Professional und
  Professional Plus, auf Deutsch.

  Bewusst **ohne Update-Prüfung**: Für abgekündigte Fassungen gibt es keine
  Versionsübersicht mehr, die man sinnvoll abfragen könnte, und ein Vergleich
  wäre ohnehin gegenstandslos. Diese Einträge fassen weder den
  Online-Versionscheck noch das Deployment Tool an.

  Bewusst **ohne Installation**: Es gibt nur den Download, und der öffnet den
  **Standardbrowser**. Das Programm lädt selbst nichts herunter und legt nichts
  im Paketordner ab — wo die Datei landet, entscheidet allein der Browser.

  Zwei Schaltflächen je Zeile:

  - **Medium (.img)** — das komplette Sicherungsmedium. Es enthält beide
    Architekturen: `setup.exe` installiert 32 Bit, `Office\setup64.exe`
    installiert 64 Bit. Deshalb gibt es dafür nur eine Zeile je Edition.
  - **Installer 32/64 Bit** — der kleine Click-to-Run-Starter. Die Bitzahl folgt
    dem Umschalter oben im Fenster, die Beschriftung ändert sich mit.

  Die Statuszeile nennt das Ende des Supports (2013: 11.04.2023,
  2016: 14.10.2025). *Professional Plus 2013* ist rot gekennzeichnet — diese
  Edition kam überwiegend als MSI, der Click-to-Run-Weg ist unsicher.

  Das Suchfeld gilt auch hier: `2013` blendet genau die vier Editionen von 2013
  ein, alles andere aus.

### Stand 1.7.0 – 2026-08-16

#### Behoben

- **Offline war nicht wirklich offline.** Bei der Offline-Installation wurde
  bisher nur `SourcePath` in die Konfiguration geschrieben. Das genügt nicht:
  Ohne Versionsangabe fragt das Deployment Tool beim CDN nach, welcher Build
  für den Kanal gerade der aktuelle ist, und will genau den installieren. Ist
  der örtliche Bestand älter — der Normalfall, sobald ein paar Wochen ins Land
  gehen —, lädt es die fehlende Version aus dem Internet. Der Offline-Ordner
  wurde dabei faktisch übergangen. Genau das ist das Verhalten, das mit einem
  zentralen Deployment Tool und `setup.exe /configure <XML>` beobachtet wurde.

  Jetzt wird zusätzlich die tatsächlich vorliegende Version festgeschrieben
  (`Version="16.0.…"`), und dazu der Kanal, wie von Microsoft empfohlen. Steht
  in der Vorlage bereits ein `Channel`, bleibt er unangetastet. Protokoll und
  Rückfrage vor dem Start nennen die festgeschriebene Version.

  Betroffen war nur die **Installation**. Beim **Herunterladen** bleibt die
  Version bewusst offen — dort soll ja gerade der neueste Stand geholt werden.
  Die Online-Installation schreibt weiterhin weder `SourcePath` noch `Version`.

### Stand 1.6.1 – 2026-08-15

#### Behoben

- **Der alte Stand wurde nicht entfernt** — weder beim einzelnen noch beim
  Sammel-Update. Im Protokoll stand
  `Access to the path '...\Office\Data\16.0.10417.20080' is denied`.

  Ursache: Das Deployment Tool legt die Quelldateien **schreibgeschützt** ab
  (teils zusätzlich versteckt oder als Systemdatei). `Directory.Delete` räumt
  solche Dateien nicht weg, sondern bricht mit „Zugriff verweigert" ab. Dass die
  Begleitdateien `v32_<Version>.cab` verschwanden (die gemeldeten 12 KB), die
  Ordner aber blieben, passte genau dazu.

  Vor dem Löschen werden jetzt Schreibschutz-, Versteckt- und
  System-Kennzeichen von Ordner und gesamtem Inhalt zurückgesetzt. Zusätzlich
  wird bis zu dreimal nachgefasst, falls ein Virenscanner eine frisch
  geschriebene Datei noch kurz offen hält.
- **Protokollzeile war unvollständig**: Wenn nur Begleitdateien entfernt wurden,
  stand dort `Alten Stand entfernt:  (12,1 KB frei)` mit leerer Aufzählung.
  Jetzt steht dort, was tatsächlich weg ist — Versionsnummer und/oder Anzahl der
  Begleitdateien.

### Stand 1.6.0 – 2026-08-15

#### Geändert

- **Der Firmenname ist überall entfernt.** Das Programm heißt jetzt schlicht
  *OfficeInstall*. Betroffen sind Fenstertitel, Dateiname der EXE
  (`OfficeInstall.exe`), Namensraum im Quelltext, Anwendungsmanifest,
  Arbeitsordner unter `%TEMP%\OfficeInstall`, die Absturzdatei
  (`OfficeInstall_Absturz.log`), die Kennung bei Onlineabfragen sowie
  Projektordner, Projektdatei und Dokumentation.

  **Zu beachten:** Die EXE heißt damit anders als bisher. Wird sie aus einem
  Skript oder über den Skript-Launcher gestartet, muss der Name dort
  nachgezogen werden. Alte Absturzdateien bleiben unter ihrem alten Namen
  liegen.
- **Kein Umbruch mitten im Satz mehr.** Modus-Erklärung und Trefferzahl stehen
  jetzt als eigenständige Blöcke nebeneinander: Passen sie in eine Zeile,
  bleiben sie dort — sonst rutscht „14 Installationen für 64 Bit gefunden"
  **vollständig** in die nächste Zeile, statt nach dem ersten Wort umzubrechen.

### Stand 1.5.0 – 2026-08-15

Die Oberfläche ist deutlich kompakter — Ziel war, weniger scrollen zu müssen.
Der obere Bereich braucht jetzt rund 100 Pixel weniger, jede Karte der
Produktliste rund 23 Pixel; in der Standardgröße sind damit etwa doppelt so
viele Installationen gleichzeitig sichtbar.

#### Geändert

- **Aufräum-Option nach oben gewandert**: „Alten Stand nach dem Update löschen"
  steht jetzt rechts neben der Modus-Erklärung statt in einer eigenen Zeile.
- **Modus-Erklärung und Trefferzahl in einer Zeile**: „Offline-Dateien werden
  bevorzugt … · 14 Installationen für 32 Bit gefunden".
- **Der Update-Hinweis sitzt in der Überschrift** der Produktliste und ist auf
  „Updates verfügbar: PerpetualVL2019, PerpetualVL2021" gekürzt. Die
  ausführliche Erklärung erscheint als Kurzinfo beim Darüberfahren und kostet
  keinen Platz mehr. Das breite Warnband über der Liste entfällt.
- **Ordnerzeile zusammengefasst**: Pfad, `…`, „Erneut suchen" und „Ordner der
  EXE" stehen in einer Zeile statt in zweien.
- **Karten zweizeilig statt dreizeilig**: Titel mit Basis-Kennzeichen in der
  ersten Zeile, Zustand und Dateiname in der zweiten. Die beiden Schaltflächen
  liegen nebeneinander statt übereinander. Die Architektur steht nicht mehr an
  jeder Karte — sie ist ja oben umgeschaltet; sie erscheint als Kurzinfo am
  Dateinamen.
- **Durchgehend kleinere Schrift und flachere Bedienelemente**: Titel 20 → 17,
  Karten-Titel 12 → 11,5, Zustandszeilen 10,5 → 10, Schaltflächen 27 → 24 Pixel
  hoch, Eingabefelder 28 → 25, schmalere Innenabstände.

### Stand 1.4.1 – 2026-08-15

#### Behoben

- Beim Bauen erschien die Warnung `AVLN5001: 'TextBox.Watermark' is obsolete`.
  Der Platzhaltertext des Suchfelds nutzt jetzt `PlaceholderText` — die
  Eigenschaft, die Avalonia 12 dafür vorsieht. Der Build läuft damit ohne
  Warnungen durch, das Verhalten bleibt unverändert.

### Stand 1.4.0 – 2026-08-15

#### Behoben

- **Veralteter Offline-Stand wurde in der Liste nicht angezeigt**, obwohl das
  Protokoll ihn nannte. Die online angebotenen Versionen wurden nur an die
  gerade sichtbaren Zeilen geschrieben — beim Umschalten der Architektur gingen
  sie verloren, und eine veraltete 32-Bit-Zeile blieb fälschlich grün. Sie
  werden jetzt je Installationsbasis zentral gehalten und beim Aufbau der Liste
  immer angewandt, unabhängig von Architektur und Suchfilter.

#### Geändert

- **Ein Durchlauf je Installationsbasis statt einer je Konfigurationsdatei.**
  Bisher wurde das Deployment Tool 28-mal gestartet — für jede der 28
  XML-Dateien einmal, obwohl es nur 8 Basen gibt. Jetzt entsteht je Basis
  **eine** gemeinsame Konfiguration mit allen Produkten dieser Basis (das
  Deployment Tool erlaubt mehrere `<Product>`-Einträge in einem `<Add>`), und
  es läuft ein einziger Durchlauf. Geladen wird dieselbe Menge, nur ohne die
  siebenfache Wiederholung.
- Die Sammel-Datei enthält bewusst nur `<Add>`; Angaben wie `RemoveMSI`,
  `Display` oder `AppSettings` betreffen die Installation und haben beim
  Herunterladen nichts zu suchen. Der Kanal wird aus dem Ordnernamen
  ausdrücklich gesetzt.

#### Neu

- **Alter Stand wird nach dem Update entfernt.** Das Deployment Tool lässt die
  vorherige Version in `Office\Data` stehen — nach ein paar Aktualisierungen
  liegen dort mehrere Gigabyte Altlast. Entfernt werden ausschließlich Ordner
  mit einer *kleineren* Versionsnummer und die zugehörigen
  `v32_<Version>.cab` / `v64_<Version>.cab`; `v32.cab`, `v64.cab` und alles
  Übrige bleiben unangetastet. Der freigewordene Platz steht im Protokoll.
  Über die Option **Alten Stand nach dem Update löschen** abschaltbar
  (standardmäßig an).
- **Der Knopf heißt jetzt „Alle Offline-Bestände aktualisieren oder
  runterladen"** und arbeitet auch Basen ab, in denen noch gar keine Dateien
  liegen. Die Rückfrage zeigt je Basis, was passiert — `16.0.14334.20440 ->
  16.0.14334.20848`, „aktuell, wird nur geprüft" oder „wird komplett geladen" —
  und warnt ausdrücklich, wenn dabei mehrere Gigabyte neu geladen werden.

### Stand 1.3.0 – 2026-08-13

#### Behoben

- **Der Versionsabgleich hat nie funktioniert — die Adresse war falsch.**
  Abgefragt wurde
  `officecdn.microsoft.com/pr/<GUID>/Office/Data/VersionDescriptor.xml`.
  Das CDN beantwortet diesen Pfad mit **HTTP 400**; ausgeliefert werden dort nur
  `.cab`-Dateien, die XML-Datei nicht. Weder ein anderer Hostname noch eine
  andere Kennung im Aufruf konnten daran etwas ändern.

  Stattdessen wird jetzt die Versionsübersicht von Microsoft ausgewertet:

  ```
  https://clients.config.office.net/releases/v1.0/OfficeReleases
  ```

  Ein einziger Aufruf liefert alle Installationsbasen. Die Zuordnung erfolgt
  über die Kanalkennung (`channelId`, z. B. `PerpetualVL2021`) **und** über die
  GUID in `cdnBaseUrl` — sie hält damit auch, wenn Microsoft die Anzeigenamen
  ändert.

#### Neu

- **Netzprüfung vorgeschaltet.** Vor dem Abgleich wird einmal geprüft, ob
  überhaupt eine Internetverbindung besteht — gegen denselben Endpunkt, den auch
  Windows für seine Netzwerkerkennung nutzt
  (`msftconnecttest.com`). Ist der Rechner offline, steht genau **eine** Zeile im
  Protokoll statt einer Fehlermeldung je Installationsbasis. Der
  Deployment-Tool-Bereich vermerkt in diesem Fall „Rechner offline – kein
  Abgleich" statt fälschlich „aktueller Stand".
- Auch **Deployment Tool laden/aktualisieren** prüft vorher die Verbindung und
  meldet sich mit einem klaren Hinweis, statt in einen Zeitablauf zu laufen.

#### Geändert

- Statt acht Einzelabfragen (eine je Basis und Architektur) gibt es nur noch
  einen Aufruf. Das Protokoll bleibt entsprechend kurz.
- Erfolgreiche Antworten werden für die Laufzeit gemerkt, Fehlschläge weiterhin
  nicht.

### Stand 1.2.0 – 2026-08-13

#### Behoben

- **Der Versionsabgleich mit dem Microsoft-CDN schlug immer fehl.** Der Aufruf
  ging ohne Kennung (`User-Agent`) hinaus; der CDN-Vorposten beantwortet solche
  Anfragen je nach Regelwerk mit `403`. Genau daran lag es, dass die Abfrage der
  Downloadseite (die eine Kennung mitschickte) funktionierte, die des CDN aber
  nicht. Jetzt schicken beide Wege eine Kennung mit.
- **Fehler werden nicht mehr verschluckt.** Statt „Keine Auskunft vom
  Microsoft-CDN erhalten" steht nun je Installationsbasis im Protokoll, woran es
  gelegen hat — HTTP-Status, Zeitüberschreitung, Namensauflösung oder
  Proxy-Meldung im Klartext.
- **Ausweichadresse**: Antwortet `officecdn.microsoft.com` nicht, wird
  `officecdn-microsoft-com.akamaized.net` versucht — derselbe Inhalt über die
  Akamai-Verteilung, die Microsoft dafür verwendet.
- **Fehlschläge werden nicht mehr zwischengespeichert.** Bisher merkte sich das
  Programm auch ein „ging nicht", sodass ein späterer Versuch bis zum Neustart
  scheiterte. Gemerkt werden jetzt nur noch erfolgreiche Antworten.
- Die Zeitgrenze wird je Abfrage gesetzt statt am wiederverwendeten Client, wo
  sie nach der ersten Anfrage ohnehin nicht mehr änderbar war.

#### Neu

- **Alle Offline-Bestände aktualisieren.** Eine Schaltfläche zieht sämtliche
  vorhandenen Bestände nach — beide Architekturen, alle Installationsbasen, jede
  Konfiguration, nacheinander. Vorher zeigt eine Übersicht, was bearbeitet wird
  und bei wie vielen Basen online ein neuerer Stand bekannt ist. Während des
  Laufs erscheint der Fortschritt („3 von 16: x64\PerpetualVL2021 · Office 2021
  Pro Plus"), am Ende eine Bilanz aus Erfolgen und Fehlern.
- **Abbrechen** während der Sammel-Aktualisierung: Der gerade laufende Download
  wird noch zu Ende geführt, danach wird angehalten.

Bearbeitet werden nur Basen, in denen bereits Quelldateien liegen. Ein neuer
Bestand wird bewusst nicht nebenbei angelegt — das wären pro Basis mehrere
Gigabyte. Dafür gibt es weiterhin die Schaltfläche an der einzelnen Zeile.

### Stand 1.1.0 – 2026-08-13

#### Neu

- **Suchfeld über der Produktliste.** Gesucht wird in Klartextname,
  Produktkennung, Dateiname, Installationsbasis und Architektur. Mehrere durch
  Leerzeichen getrennte Begriffe müssen alle zutreffen — `2021 pro` führt also
  direkt zu Office 2021 Pro Plus. Die Statuszeile zeigt, wie viele der
  vorhandenen Einträge gerade passen.
- **Deployment Tool holen und aktualisieren.** Der Zustand der `setup.exe` steht
  jetzt im oberen Bereich: gefundene Version, Vergleich mit der von Microsoft
  angebotenen, farbige Kennzeichnung. Auf Klick wird die aktuelle Fassung vom
  **offiziellen Microsoft Download Center** geladen, mit
  `/quiet /extract:` entpackt und an **allen** Stellen im Paket ersetzt, an
  denen bisher eine `setup.exe` lag. War gar keine vorhanden, landet sie im
  Paketordner. Der Abgleich läuft ohne Download: Die angebotene Version steckt
  im Dateinamen (`officedeploymenttool_20228-20124.exe` → 16.0.20228.20124),
  heruntergeladen wird nur, wenn es wirklich etwas Neueres gibt.
- **Offline-Bestand anlegen und nachziehen.** Jede Zeile hat eine zweite
  Schaltfläche — *Offline laden*, *Offline aktualisieren* oder
  *Offline erneuern*, je nach Zustand. Dahinter steckt
  `setup.exe /download` mit einem ausdrücklich gesetzten `SourcePath`, damit die
  Dateien sicher im Ordner der jeweiligen Installationsbasis landen und nicht
  dort, wo zufällig die `setup.exe` liegt. Vorhandene Dateien werden vom
  Deployment Tool nicht erneut geladen, es wird also nur die Lücke gefüllt.
  Nach dem Download wird automatisch neu eingelesen.

#### Geändert

- `InstallPlan` kennt jetzt den Schalter (`configure` oder `download`). Beim
  Herunterladen läuft das Deployment Tool ohne eigenes Fenster.
- Beim Filtern der Liste bleiben bereits ermittelte Online-Versionen erhalten,
  es wird also nicht bei jedem Tastendruck erneut beim CDN nachgefragt.

### Hinweise

- Bezugsquelle für das Deployment Tool ist ausschließlich
  <https://www.microsoft.com/en-us/download/details.aspx?id=49117>. Die im Netz
  kursierende Abkürzung `officecdn.microsoft.com/pr/wsus/setup.exe` wird bewusst
  nicht verwendet — Microsoft hat auf Nachfrage bestätigt, dass das kein
  offizieller Downloadweg ist.
- Sollte Microsoft den Aufbau der Downloadseite ändern, lässt sich die Adresse
  dauerhaft in `Versionscheck\ODT-Url.txt` hinterlegen; ohne diese Datei wird
  der Link automatisch von der Seite gelesen. Schlägt beides fehl, bietet das
  Programm an, die Downloadseite im Browser zu öffnen.

### Stand 1.0.0 (erste lauffähige Fassung) – 2026-08-13

Erste Fassung – Ablösung der `start.bat` des OfficeInstall-Pakets durch eine
kompilierte Windows-Anwendung (C# / Avalonia / .NET 10), technisch und optisch
an den übrigen übrigen Werkzeugen ausgerichtet.

### Unverändert übernommen

- Dieselben Konfigurationsdateien im gewohnten Aufbau
  (`x32`/`x64` je Installationsbasis) – es muss nichts umgestellt werden.
- Installation weiterhin über `setup.exe /configure <Konfiguration>` des Office
  Deployment Tools; die Original-XMLs bleiben unangetastet.
- UAC-Erhöhung beim Start, jetzt über das `app.manifest` statt über eine
  erzeugte `getadmin.vbs`.
- Paketstand aus `Versionscheck\Version.txt` wird gelesen und angezeigt.

#### Neu

- **Katalog statt festem Menü**: Angeboten wird genau das, wofür eine XML-Datei
  vorliegt. Neue Dateien erscheinen ohne Codeänderung, fehlende tauchen nicht
  auf. Der Produktname wird aus `<Product ID="…"/>` gelesen und in Klartext
  übersetzt.
- **Installationsbasen strikt getrennt**: Current, PerpetualVL2019,
  PerpetualVL2021 und PerpetualVL2024 werden je Ordner ausgewertet; Quelldateien
  einer Basis werden nie für eine andere verwendet.
- **Drei Modi**: Automatisch (offline bevorzugt), Online (immer aus dem
  Internet) und Offline (nur aus vorliegenden Dateien).
- **Selbstständige Offline-Erkennung**: `Office\Data` neben der `setup.exe` wird
  gefunden, die vorliegende Version und die Größe werden angezeigt.
- **Warnung bei veraltetem Offline-Stand**: Die online angebotene Version wird je
  Basis über `VersionDescriptor.xml` des Microsoft-CDN abgefragt und mit den
  Offline-Dateien verglichen. Ist online etwas Neueres verfügbar, erscheint ein
  Warnband, die Zeile wird gelb und vor der Offline-Installation kommt eine
  Rückfrage. Ohne Internet entfällt der Abgleich stillschweigend.
- **Deterministische Modi**: Für Offline wird eine Kopie der Konfiguration mit
  gesetztem `SourcePath` erzeugt, für Online eine Kopie ohne `SourcePath` in
  einem leeren Arbeitsordner samt `setup.exe`. Damit ist die Quelle festgelegt
  und nicht dem Zufall überlassen.
- **Rückfrage vor dem Start** mit Produkt, Architektur, Basis und Quelle – die
  Installation entfernt vorhandene Office-Versionen (`RemoveMSI`).
- **Auf das Ende wird gewartet**: Der Rückgabewert des Deployment Tools landet im
  Protokoll, Fehler werden gemeldet statt übersehen.
- **Prüfung auf setup.exe**: Fehlt sie, wird die Zeile rot markiert und der Grund
  genannt, statt dass die Installation ins Leere läuft.
- **Zweisprachig** (Deutsch/Englisch) und **Hell-/Dunkelmodus**, beides beim
  Start aus den Windows-Einstellungen übernommen.

### Bewusst nicht übernommen

- Die Selbstaktualisierung aus `Batch\Onlinecheck.bat`: Sie hat per `aria2c.exe`
  eine Batch-Datei von SharePoint geladen und ungeprüft ausgeführt. Eine
  kompilierte Anwendung, die heruntergeladenen Fremdcode ausführt, ist ein
  Einfallstor und fällt Virenscannern zu Recht auf. `aria2c.exe` wird damit
  nicht mehr gebraucht. Eine Aktualisierungsmeldung ohne Codeausführung lässt
  sich wie im Windows DaSi Tool nachrüsten.

### Technik

- `OfficeCatalog`, `OfficeConfiguration`, `OfflineSource`, `OnlineVersionService`
  und `InstallRunner` sind frei von UI-Bezügen und dadurch einzeln testbar;
  51 Testfälle decken Katalogaufbau, Offline-Erkennung, Auswertung des
  VersionDescriptors und die Erzeugung der Konfigurationskopien ab.
- Unerwartete Fehler landen in
  `%USERPROFILE%\Desktop\OfficeInstall_Absturz.log`.
