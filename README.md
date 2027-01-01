<div align="center">

# OfficeInstall

**Microsoft Office installieren — online oder aus vorliegenden Offline-Dateien, mit Warnung bei veraltetem Stand.**

![Version](https://img.shields.io/badge/Version-1.6.2-blue)
![Platform](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)
![.NET](https://img.shields.io/badge/.NET-10-512BD4)

</div>

---

Die native Ablösung für die `start.bat` des OfficeInstall-Pakets. Gleiche Aufgabe,
gleiche Konfigurationsdateien — aber als kompilierte Windows-Anwendung mit
derselben Technik und Optik wie das *Windows DaSi Tool*, der *Skript-Launcher*
und die *Inventarisierung*.

![Hauptfenster: Paketordner, Installationsbasen mit Offline-Stand und Protokoll](docs/bilder/hauptfenster.png)

<details>
<summary>Helle Darstellung</summary>

![Hauptfenster in heller Darstellung](docs/bilder/hauptfenster-hell.png)

</details>

### Neu in 1.6.1 und 1.6.2

- **Startet schneller, und die EXE ist etwa halb so groß:** OfficeInstall wird
  vorab komplett in Maschinencode übersetzt (Native AOT). Es bleibt bei einer
  EXE ohne Installation.
- **Was ist neu?** Beim ersten Start nach einem Update zeigt OfficeInstall
  einmal, was sich geändert hat, auf Englisch, wenn es so eingestellt ist —
  siehe [Selbstaktualisierung](#selbstaktualisierung).
- **Eine fremde DLL neben der EXE wird nicht geladen:** Es gelten nur die
  geprüften, eingebauten Grafik-DLLs. Lässt sich eine davon nicht laden, kommt
  gleich die eigene Meldung statt eines Fensters von Windows.

### Neu in 1.6.0

- **Programme wählen:** **Programme: alle** neben der Suche — z. B. **Nur Word,
  Excel, PowerPoint** mit einem Klick, ohne XML-Dateien zu kopieren.
- **Sprachen und Korrekturhilfen wählen:** **Sprache: Deutsch** daneben —
  weitere Office-Sprachen oder nur die Rechtschreibprüfung einer Sprache. Wird
  beim Offline-Laden mitgeladen.
- **„Vorlagen-Stand“ statt „Paketstand“** in der Kopfzeile — es ist die Ausgabe
  der XML-Vorlagen, nicht die Office-Version.

Mehr dazu unter [Programme und Sprachen wählen](#programme-und-sprachen-wählen).

### Neu in 1.5.1

- **Ein abgebrochener Download gilt nicht mehr als „aktueller Stand“.** Bis
  ein Download bestätigt fertig ist, bleibt der vorherige Stand gültig; die
  Zeile zeigt *Download unvollständig* und bietet **Offline fortsetzen** an.
- **Nach der Installation wird nachgesehen**, ob das Produkt wirklich
  eingetragen ist — erst dann heißt es „Fertig!“ und das Fenster schließt sich.
- **`setup.exe` wird vor jedem Start geprüft** (Signatur von Microsoft), und der
  Browser öffnet sich ohne Administratorrechte.
- **Rückfrage beim Schließen**, solange das Deployment Tool noch arbeitet.
- **Aufgeräumte Kopfzeile:** Die drei Optionen sind jetzt Umschalt-Knöpfe in
  der Zeile mit **Deployment Tool prüfen** und **Downloadseite** — eingeschaltet
  blau mit Haken. Oben stehen nur noch Titel, Hell/Dunkel und Sprache.

### Neu in 1.5.0

- **Nur die EXE genügt:** Die Vorlagen stecken in der EXE, das Deployment Tool
  holt sie beim ersten Start selbst — siehe [Erster Start](#erster-start-nur-die-exe-genügt).
- **Sichereres Update:** Programm-Updates nur mit Prüfsumme über https, das
  Deployment Tool muss von Microsoft signiert sein, und der Austausch der EXE
  klappt jetzt auch bei Umlauten im Benutzernamen.
- **Downloads werden nachgeprüft**, statt dem Rückgabewert blind zu glauben.
- **Protokoll als Datei** unter `%LOCALAPPDATA%\OfficeInstall\Protokoll.txt`.
- Zwei gleichzeitig geöffnete Fenster stören sich nicht mehr, die Oberfläche
  springt nicht mehr.

Alle Einzelheiten stehen im [CHANGELOG](CHANGELOG.md).

---

## Was sich gegenüber der start.bat ändert

Das alte Menü hatte 28 fest verdrahtete Einträge. Stand eine XML-Datei nicht
(mehr) im Ordner, lief die Auswahl trotzdem los und `setup.exe` brach ab.

Der Launcher **liest den Paketordner aus**: Angeboten wird genau das, wofür auch
eine Konfigurationsdatei vorhanden ist. Kommt eine XML dazu, erscheint sie ohne
Codeänderung in der Liste; fehlt eine, taucht sie gar nicht erst auf.

Der Produktname kommt dabei aus der Datei selbst (`<Product ID="…"/>`) und wird
in Klartext übersetzt — aus `HomeStudent2019Retail` wird
*Office 2019 Home und Student*.

---

## Installationsbasen bleiben getrennt

`Current`, `PerpetualVL2019`, `PerpetualVL2021` und `PerpetualVL2024` sind
eigenständige Installationsbasen. Sie lassen sich nicht mischen: Aus
PerpetualVL2021 kann nur installiert werden, was dort als XML liegt, und die
Quelldateien einer Basis werden nie für eine andere verwendet.

Der Katalog wird deshalb strikt je Basis aufgebaut:

| | |
| --- | --- |
| **Current** | Microsoft 365 und die Retail-Versionen (Home & Student, Home & Business) |
| **PerpetualVL2019** | Volumenlizenz 2019 (Standard, Pro Plus) |
| **PerpetualVL2021** | Volumenlizenz 2021 (Standard, Pro Plus) |
| **PerpetualVL2024** | Volumenlizenz 2024 (Standard, Pro Plus) |

Über den Umschalter **64 Bit / 32 Bit** wird zwischen den Ordnern `x64` und
`x32` gewechselt.

---

## Online und Offline

| Modus | Verhalten |
| --- | --- |
| **Automatisch** | Liegen Offline-Dateien vor, wird daraus installiert — sonst aus dem Internet. Das entspricht dem Verhalten der alten `start.bat`. |
| **Online** | Immer aus dem Internet, auch wenn Offline-Dateien vorhanden sind. |
| **Offline** | Nur aus den vorliegenden Dateien. Fehlen sie, wird der Vorgang mit einem Hinweis abgelehnt statt heimlich online zu installieren. |

### Erkennung der Offline-Dateien

`setup.exe /download <Konfiguration>` legt die Quelldateien neben der `setup.exe`
in einem Ordner `Office\Data` ab — darin je ein Unterordner pro Version und die
passende `v32.cab` beziehungsweise `v64.cab`. Genau danach sucht der Launcher
selbstständig:

```
x64\PerpetualVL2021\Office\Data\16.0.17928.20216\...
x64\PerpetualVL2021\Office\Data\v64.cab
```

Gefundene Dateien erscheinen mit Version und Größe direkt an der jeweiligen
Zeile. Es muss also niemand von Hand angeben, ob offline installiert werden kann.

Als brauchbar gilt ein Bestand nur **mit** der passenden Cab-Datei und nur mit
Versionsordnern, deren Download bestätigt abgeschlossen ist (siehe
[Unfertige Downloads](#unfertige-downloads)). Fehlt eins von beidem, steht das
an der Zeile, und im Modus *Automatisch* wird online installiert statt mitten
in der Installation zu scheitern.

### Warum überhaupt zwei Modi

Ohne `SourcePath` sucht das Deployment Tool die Quelldateien im Ordner der
`setup.exe` und geht erst danach ins Internet. Für die beiden ausdrücklichen
Modi genügt es deshalb nicht, einfach die vorhandene XML zu starten:

- **Offline** — es wird eine Kopie der Konfiguration mit gesetztem `SourcePath`
  **und festgeschriebener Version** erzeugt. Damit steht fest, aus welchem
  Ordner und welcher Stand installiert wird.
- **Online** — die Kopie wird ohne `SourcePath` in einen leeren Arbeitsordner
  unter `%TEMP%\OfficeInstall\<Prozessnummer>` gelegt, zusammen mit einer Kopie der
  `setup.exe`. Da dort keine Quelldateien liegen, lädt das Tool aus dem Internet.

Die Originaldateien im Paketordner werden dabei **nicht verändert**.

Jedes Fenster hat seinen **eigenen** Arbeitsordner
`%TEMP%\OfficeInstall\<Prozessnummer>`. Er wird **nach jedem Vorgang und beim
Beenden wieder entfernt**. Beim Start verschwinden zusätzlich die Ordner von
Fenstern, die nicht mehr laufen (etwa nach einem Absturz) — die eines zweiten,
gleichzeitig geöffneten Fensters bleiben unangetastet. Früher teilten sich
beide einen Ordner, und das eine räumte dem anderen die Konfiguration unter dem
laufenden Deployment Tool weg.

Wird das Fenster geschlossen, während noch ein Vorgang läuft, bleibt der Ordner
stehen: Dort liegt dann die Konfigurationsdatei, mit der `setup.exe` gerade
arbeitet. Aus demselben Grund räumt ein später gestartetes Fenster die Ordner
beendeter Fenster erst weg, wenn sie zwölf Stunden alt sind.

### Warum `SourcePath` allein nicht genügt

`SourcePath` sagt nur, **wo** gesucht wird — nicht, **was**. Ohne
Versionsangabe fragt das Deployment Tool beim CDN nach, welcher Build für den
Kanal gerade der aktuelle ist, und will genau den installieren. Liegt vor Ort
ein älterer Stand, lädt es die fehlende Version aus dem Internet: Der
Offline-Ordner wird faktisch übergangen, obwohl `SourcePath` korrekt gesetzt
ist. Das erklärt das häufig beobachtete „es lädt trotzdem alles aus dem Netz".

Deshalb schreibt die Offline-Installation zusätzlich die tatsächlich
vorliegende Version fest:

```xml
<Add SourcePath="…\x64\PerpetualVL2021" Version="16.0.19426.20186"
     Channel="PerpetualVL2021" OfficeClientEdition="64">
```

Der Kanal gehört laut Microsoft zur Versionsangabe dazu und kommt immer aus dem
Ordner — siehe den nächsten Abschnitt. Im Protokoll erscheint dann die Zeile
`Version festgeschrieben: … - es wird nichts aus dem Internet geladen.`

Beim **Herunterladen** bleibt die Version bewusst offen — dort soll ja gerade
der neueste Stand geholt werden.

### Der Ordner bestimmt den Kanal

Steht in einer Konfigurationsdatei ein anderer Kanal, als der Ordner vorgibt —
etwa `Channel="PerpetualVL2021"` in einer Datei unter `x64\PerpetualVL2019` —,
lehnt das Deployment Tool die Installation rundheraus ab:

> This product can't be installed on the selected update channel.

Ein Volumenlizenz-Produkt von 2019 lässt sich auf dem 2021er-Kanal eben nicht
installieren. Deshalb trägt das Programm in seine Arbeitskopie **immer den Kanal
des Ordners** ein — beim Installieren wie beim Herunterladen. Die Datei im
Paketordner bleibt unverändert; die Abweichung wird aber im Protokoll gemeldet,
mit Dateinamen, damit sie sich dort berichtigen lässt.

---

## Erster Start: nur die EXE genügt

Wer nur `OfficeInstall.exe` hat — selbst gebaut oder heruntergeladen —, muss
nichts weiter besorgen. Beim ersten Start richtet sich das Programm selbst ein:

| | Was | Woher |
| --- | --- | --- |
| **1** | Konfigurationsvorlagen (`x32\`, `x64\`, Vorlagen-Stand) | **in der EXE eingebaut** — wird sofort ausgepackt, ohne Internet |
| **2** | Office Deployment Tool (`setup.exe`) | direkt vom Microsoft Download Center |
| **3** | Offline-Bestand *(kann warten)* | mehrere Gigabyte, nur für Installationen ohne Internet — nie automatisch |

Danach steht die Produktliste da. Was passiert ist, steht im Protokoll; Fenster
gibt es dabei keine.

Ohne Internet werden die Vorlagen trotzdem ausgepackt; das Deployment Tool
bleibt dann als offener Schritt in der Einrichtungshilfe stehen und lässt sich
mit **Tool laden** nachholen, sobald wieder Verbindung besteht.

![Erster Start mit nur der EXE: Vorlagen sind ausgepackt, das Deployment Tool fehlt noch, weil keine Internetverbindung besteht](docs/bilder/erster-start.png)

### Woher die eingebauten Vorlagen kommen

Beim Bauen wandert der Inhalt von `package\` aus dem Repository in die EXE —
alle XML-Dateien unter `x32\` und `x64\` sowie `package\Versionscheck\Version.txt`
mit dem Vorlagen-Stand. Ausgepackt wird über denselben abgesicherten Weg wie beim
Einspielen von `configs.zip`: nur XML-Dateien unter `x32\`/`x64\` und die
Versionsdatei, nichts außerhalb des Paketordners, der Offline-Bestand bleibt
unberührt.

Neuere Vorlagen kommen weiterhin über die Veröffentlichung der Konfigurationen:
Das Programm vergleicht den Vorlagen-Stand und bietet sie oben im Fenster an. Beim
Veröffentlichen neuer Konfigurationen zieht der Workflow `Version.txt` in
`package\` mit, damit die nächste EXE den richtigen Stand eingebaut hat.

### Nicht von selbst: Downloads, Desktop, Dokumente, `%TEMP%`

Liegt die EXE direkt in einem dieser Ordner — oder irgendwo **unter** `%TEMP%`,
etwa weil sie direkt aus dem ZIP im Explorer gestartet wurde —, startet die
Einrichtung **nicht** von selbst: Dort landeten `x32`, `x64`, `Versionscheck`
und `setup.exe` lose zwischen allem anderen, oder in einem Ordner, der beim
Schließen des Archivs verschwindet. Dann bleibt die Einrichtungshilfe mit einem Hinweis
stehen; **Alles Nötige einrichten** erledigt es mit einem Klick. Besser: die
EXE in einen eigenen Ordner legen.

--- | --- | --- |
| **1** | Konfigurationsdateien | Holt die Vorlagen aus der Veröffentlichung — wenige Kilobyte |
| **2** | Office Deployment Tool | Holt `setup.exe` vom Microsoft Download Center |
| **3** | Offline-Bestand *(kann warten)* | Mehrere Gigabyte, nur für Installationen ohne Internet |

Erledigte Schritte bekommen ein grünes Häkchen. Sobald 1 und 2 stehen,
verschwindet die Anleitung und die Produktliste erscheint. **Alles Nötige
einrichten** erledigt beide der Reihe nach.

Liegt die EXE in *Downloads*, auf dem *Desktop* oder in `%TEMP%`, weist das
Programm darauf hin: Dorthin gehört kein Paketordner, denn Vorlagen und
Offline-Bestand landen daneben.

---

## Selbstaktualisierung

Beim Start holt das Programm **eine** Datei:

```
https://raw.githubusercontent.com/Tinnitus97/OfficeInstall/main/update.json
```

Darin stehen zwei getrennte Stände:

| | Nummer | Woher | Was passiert |
| --- | --- | --- | --- |
| **Programm** | `1.2.1` aus der EXE | Release `v1.2.1` | Neue EXE laden, Prüfsumme vergleichen, austauschen, neu starten |
| **Konfigurationen** | `Versionscheck\Version.txt` | Release `configs-70` | `configs.zip` laden, XML-Dateien in den Paketordner schreiben |

Gibt es etwas Neueres, erscheint über der Produktliste ein Streifen mit den
passenden Schaltflächen — gibt es nichts, kostet das keinen Pixel.
**Heruntergeladen und ersetzt wird nichts ohne Rückfrage.**

Beim ersten Start nach einem Programm-Update zeigt OfficeInstall einmal
**Was ist neu?**, bei übersprungenen Versionen alles seither. Der Text kommt
aus dem eingebauten `CHANGELOG.md` bzw. `CHANGELOG.en.md`, je nach
eingestellter Sprache. An anderen PCs und bei späteren Starts erscheint er nicht.

### Warum nicht die GitHub-Schnittstelle

`api.github.com` erlaubt ohne Anmeldung nur **60 Abrufe je Stunde und
IP-Adresse**. In einer Firma sitzen alle Rechner hinter derselben Adresse — nach
60 Programmstarts wäre Schluss. Und ein Zugangstoken hat in einer verteilten EXE
nichts zu suchen. `raw.githubusercontent.com` wird über ein Auslieferungsnetz
bereitgestellt und kennt diese Grenze nicht.

Eine abweichende Adresse lässt sich in `Versionscheck\Update-Url.txt`
hinterlegen (eine Zeile, vollständige `https://…`-Adresse) — etwa für ein
internes Spiegelverzeichnis. Eine `http://`-Zeile wird übergangen.

### Was beim Einspielen geschützt ist

- Übernommen wird **nur**, was unter `x32\` oder `x64\` liegt, genau eine Ebene
  tief und auf `.xml` endet — dazu `Versionscheck\Version.txt`. Eine EXE im
  Archiv, eine `.cab`, ein Pfad mit `..\`: alles wird übergangen.
- **Gelöscht wird nichts.** Der Offline-Bestand (`Office\Data`, mehrere
  Gigabyte) wird nicht angefasst.
- Vor dem Einspielen wird die **SHA256-Summe** gegen die Angabe in `update.json`
  geprüft. Stimmt sie nicht, wird die Datei verworfen. Die Summe ist
  **Pflicht**: Ein Eintrag ohne sie oder mit einer `http://`-Adresse gilt als
  nicht vorhanden — eingespielt wird ja eine EXE, die mit Administratorrechten
  startet.

### Warum die EXE sich nicht selbst überschreibt

Eine laufende EXE kann das unter Windows nicht. Deshalb übernimmt es die
**neue** Fassung: Die alte lädt sie nach `%TEMP%\OfficeInstall-Update`, startet
sie mit `--austausch <Ziel> <Prozessnummer>` und beendet sich. Die neue wartet,
bis die alte weg ist, kopiert sich an deren Stelle (mit mehreren Versuchen,
falls Windows oder ein Virenscanner die Datei noch kurz festhält) und startet
das Programm am gewohnten Ort neu — ohne Fenster dazwischen und ohne zweite
UAC-Abfrage.

Früher erledigte das ein Batch-Skript. Das scheiterte an jedem Benutzernamen
mit Umlaut: `cmd.exe` liest Batchdateien in der OEM-Codepage, aus
`C:\Users\Jürgen` wurde `C:\Users\J├╝rgen`, und weil das Skript unsichtbar lief,
hing es still an `pause`.

Schlägt das Ersetzen fehl — fehlende Schreibrechte, oder das Programm läuft an
einem anderen Arbeitsplatz aus demselben Ordner —, startet die alte Fassung
wieder und meldet den Grund.

Unmittelbar vor dem Start der neuen Fassung wird ihre Prüfsumme ein zweites Mal
verglichen, und die Datei bleibt bis nach dem Start gesperrt: Zwischen Download
und Start lässt sie sich nicht austauschen.

---

## Suchen statt scrollen

Über der Liste sitzt ein Suchfeld. Gesucht wird in Klartextname,
Produktkennung, Dateiname, Installationsbasis und Architektur — mehrere durch
Leerzeichen getrennte Begriffe müssen alle zutreffen:

| Eingabe | Ergebnis |
| --- | --- |
| `2021` | alles rund um Office 2021 |
| `2021 pro` | nur Office 2021 Pro Plus |
| `perpetual` | alle Volumenlizenz-Basen |
| `365` | Microsoft 365 Business und Apps for Enterprise |
| `AppsBusiness` | die Zeile zu `configuration_AppsBusiness.xml` |

Das `✕` daneben leert die Suche wieder. Die Suche gilt auch für den Bereich
*Ältere Fassungen* — `2013` blendet dort genau die vier Editionen von 2013 ein.

---

## Programme und Sprachen wählen

Rechts neben der Suche sitzen zwei Knöpfe. Beide gelten für Installationen aus
dem geöffneten Fenster und landen nur in der **Kopie** der Vorlage, die das
Programm vor jedem Start anlegt — die XML-Dateien im Paket bleiben, wie sie sind.
Ein Vorlagen-Update kann also nichts überschreiben, und beim nächsten Start gilt
wieder die Vorlage. Weicht die Auswahl von der Vorlage ab, ist der Knopf blau
umrandet.

![Auswahl der Programme: Word, Excel und PowerPoint gewählt, die übrigen abgewählt](docs/bilder/programme.png)

**Programme: alle** — blau mit Haken heißt *wird installiert*. Abgewählte
Programme werden als `<ExcludeApp ID="…"/>` ergänzt; was die Vorlage ohnehin
weglässt (Skype for Business, der alte OneDrive-for-Business-Client), bleibt
weggelassen. **Nur Word, Excel, PowerPoint** und **Alle** setzen die Auswahl mit
einem Klick; mindestens ein Programm bleibt immer gewählt.

![Auswahl der Sprachen: Deutsch und Englisch (USA) als Office-Sprachen, Französisch nur als Korrekturhilfe](docs/bilder/sprachen.png)

**Sprache: Deutsch** hat zwei Teile:

| | Was | In der Kopie |
| --- | --- | --- |
| **Office-Sprachen** | ganze Oberfläche samt Korrekturhilfen; die zuerst gewählte ist die Hauptsprache | ersetzt `<Language ID="…"/>` der Produkte |
| **Nur Korrekturhilfen** | Rechtschreibung, Grammatik, Silbentrennung — ohne die Oberfläche | eigenes Produkt `<Product ID="ProofingTools">` |

Für eine ganz gewählte Sprache sind die Korrekturhilfen ausgegraut — sie sind
dort schon dabei. **Wie Vorlage** stellt alles zurück.

**Offline:** Jede Sprache bringt eigene Dateien mit (`stream.x64.de-de.dat`,
`i641031.cab`). Gewählte Sprachen werden deshalb bei **Offline laden /
erneuern** und **Alle Offline-Bestände …** mitgeladen — die Sprachen der
Vorlagen immer dazu, damit der Bestand für normale Installationen brauchbar
bleibt. Fehlen gewählte Sprachen im Bestand, installiert *Automatisch* online
und schreibt den Grund ins Protokoll; im Modus *Offline* gibt es vorher eine
Meldung. Die Vorlagen setzen
`AllowCdnFallback="FALSE"` — ohne diese Prüfung bräche das Deployment Tool erst
mitten in seinem Fenster ab.

**Dauerhaft anders?** Dann weiterhin die XML-Datei unter eigenem Namen in den
Ordner der Installationsbasis kopieren und anpassen (siehe [Anpassen](#anpassen)).
**Konfigurationen einspielen** schreibt nur die Dateien aus dem Paket — eigene
Dateien bleiben erhalten.

---

## Ältere Fassungen: Office 2013 und 2016

Unter der Produktliste sitzt ein zugeklappter Bereich mit acht Einträgen —
Office 2013 und Office 2016, je Home & Student, Home & Business, Professional
und Professional Plus, auf Deutsch.

**Diese Fassungen werden nicht installiert und nicht auf Updates geprüft.** Es
gibt für sie nur den Download, und der läuft ausdrücklich über den
Standardbrowser:

| Schaltfläche | Was passiert |
| --- | --- |
| **Medium (.img)** | Öffnet das komplette Sicherungsmedium (mehrere GB). Es enthält **beide Architekturen**: `setup.exe` im Wurzelverzeichnis installiert 32 Bit, `Office\setup64.exe` installiert 64 Bit. |
| **Installer 32/64 Bit** | Öffnet den kleinen Click-to-Run-Starter. Die Bitzahl folgt dem Umschalter oben; der Rest wird während der Installation nachgeladen. |

**Wo die Datei landet, entscheidet allein der Browser** (üblicherweise
*Downloads*). Im Paketordner wird nichts abgelegt — das Programm lädt hier
selbst nichts herunter, es reicht die Adresse an Windows weiter.

### Warum getrennt vom Rest

Das Office Deployment Tool kennt nur `Current`, `PerpetualVL2019`,
`PerpetualVL2021` und `PerpetualVL2024`. Für Office 2016 gibt es **keinen**
Perpetual-Kanal, und Office 2013 bräuchte ein eigenes Deployment Tool der
Version 15. Beide werden über ihr eigenes Medium installiert — deshalb ein
eigener Bereich statt einer weiteren Zeile in der Produktliste.

### Zwei Dinge zum Mitdenken

- **Beide Fassungen sind abgekündigt** — Office 2013 seit 11.04.2023,
  Office 2016 seit 14.10.2025. Die Zeile darunter nennt das Datum.
- **Das sind Retail-Abbilder.** Sie verlangen einen Retail-Schlüssel.
  Volumenlizenz-Fassungen (ProPlus VL) gibt es auf diesem Weg nicht — die
  liegen im Microsoft 365 Admin Center. *Professional Plus 2013* ist rot
  gekennzeichnet: Diese Edition kam überwiegend als MSI, der Verteilweg ist
  unsicher.

---

## Deployment Tool holen und aktuell halten

Ohne `setup.exe` läuft nichts — deshalb steht ihr Zustand oben im Fenster:
gefundene Version, Vergleich mit der von Microsoft angebotenen und eine farbige
Kennzeichnung (grün aktuell, gelb veraltet, rot gar nicht vorhanden).

Ein Klick auf **Deployment Tool laden / aktualisieren** holt die aktuelle
Fassung vom offiziellen
[Microsoft Download Center](https://www.microsoft.com/en-us/download/details.aspx?id=49117),
entpackt sie mit `/quiet /extract:` und legt die `setup.exe` an **allen**
Stellen im Paket ab, an denen bisher eine lag — war gar keine da, landet sie im
Paketordner.

Der Abgleich kostet dabei keinen Download: Die angebotene Version steckt bereits
im Dateinamen (`officedeploymenttool_20228-20124.exe` → 16.0.20228.20124).
Geladen wird nur, wenn es wirklich etwas Neueres gibt — ohne Rückfrage und ohne
Erfolgsmeldung; was passiert ist, steht im Protokoll. Ein Fenster erscheint nur,
wenn etwas schiefgeht.

> **Zur Bezugsquelle:** Im Netz kursiert die Abkürzung
> `officecdn.microsoft.com/pr/wsus/setup.exe`. Microsoft hat auf Nachfrage
> bestätigt, dass das *kein* offizieller Downloadweg ist — deshalb wird
> ausschließlich das Download Center verwendet.
>
> Sollte Microsoft den Aufbau der Seite ändern, lässt sich die Adresse dauerhaft
> in `Versionscheck\ODT-Url.txt` hinterlegen (eine Zeile, die vollständige
> `https://download.microsoft.com/…/officedeploymenttool_*.exe`-Adresse —
> andere Server werden nicht angenommen). Schlägt beides fehl, bietet das
> Programm an, die Downloadseite im Browser zu öffnen.

**Signaturprüfung.** Bevor das geladene Paket entpackt wird und bevor die
entpackte `setup.exe` ins Paket kopiert wird, muss jede der beiden Dateien
gültig digital signiert sein, und zwar von *Microsoft Corporation* — wie unter
*Eigenschaften → Digitale Signaturen*. Sonst wird nichts ausgeführt und nichts
ersetzt.

Dieselbe Prüfung läuft **vor jedem Start** der `setup.exe` — beim Installieren,
Entfernen und Herunterladen. Die Datei startet mit Administratorrechten, liegt
aber im Paketordner oder (bei der Online-Installation) als Kopie unter `%TEMP%`,
wo auch Programme ohne diese Rechte schreiben dürfen. Von der Prüfung bis nach
dem Start bleibt sie gesperrt, damit sie niemand dazwischen austauschen kann.
Besteht eine `setup.exe` die Prüfung nicht, erscheint eine Rückfrage mit dem
Grund; *Abbrechen* ist die Vorgabe, *Trotzdem starten* gilt für die laufende
Sitzung. Die Prüfung braucht kein Internet.

---

## Offline-Bestand anlegen und nachziehen

Jede Zeile hat eine zweite Schaltfläche, deren Beschriftung sich nach dem
Zustand richtet:

| Beschriftung | Situation |
| --- | --- |
| **Offline laden** | Es liegen noch keine Quelldateien vor |
| **Offline aktualisieren** | Online gibt es einen neueren Stand |
| **Offline erneuern** | Bestand ist aktuell, wird nur geprüft |
| **Offline fortsetzen** | Ein früherer Download wurde nicht fertig |

Dahinter steckt `setup.exe /download` mit ausdrücklich gesetztem `SourcePath`,
damit die Dateien sicher im Ordner der jeweiligen Installationsbasis landen und
nicht dort, wo zufällig die `setup.exe` liegt.

**Vorhandene Dateien werden nicht erneut geladen** — das Deployment Tool
ergänzt nur, was fehlt. Ein Update auf eine neue Version zieht also lediglich
die Unterschiede nach, statt mehrere Gigabyte neu zu holen. Nach dem Download
wird der Ordner automatisch neu eingelesen, die neue Version steht sofort in
der Liste.

Der Vorgang läuft ohne eigenes Fenster und kann bei einem frischen Bestand
dauern; solange zeigt der Launcher einen Fortschrittsbalken und protokolliert
das Ergebnis.

**Nachprüfung.** Der Rückgabewert 0 des Deployment Tools allein gilt nicht als
Erfolg — bei einer abgebrochenen Verbindung oder einem Proxy endet es mitunter
„erfolgreich“, ohne etwas geladen zu haben. Danach muss in `Office\Data` ein
nicht leerer Versionsordner liegen, dazu die passende `v32.cab`/`v64.cab`, und
die Version darf nicht älter sein als die online gemeldete. Fehlt etwas, wird
der Download als fehlgeschlagen gemeldet und **nicht aufgeräumt** — der alte,
brauchbare Stand bleibt also erhalten.

### Unfertige Downloads

Das Deployment Tool legt den Ordner der neuen Version gleich zu Beginn an.
Bricht der Download ab — Netz weg, Fehler, Rechner aus —, bleibt ein halb
gefüllter Ordner mit der höchsten Versionsnummer liegen. Der galt früher als
„aktueller Stand“: grün in der Liste, und die Offline-Installation nahm genau
ihn.

Deshalb legt der Launcher vor jedem Download einen Merkzettel in `Office\Data`
ab (`download-unvollstaendig.txt`). Darin steht, welche Versionen **vorher**
vollständig da waren — nur die gelten, bis die Nachprüfung bestanden ist und
der Zettel wieder verschwindet. Solange er liegt:

- zeigt die Zeile den bisherigen Stand mit dem Zusatz *neuerer Download
  unvollständig* (oder *Offline-Download unvollständig*, wenn vorher nichts da
  war),
- heißt die Schaltfläche **Offline fortsetzen** — das Deployment Tool lädt nur
  nach, was fehlt,
- installiert *Automatisch* aus dem bisherigen Stand beziehungsweise online.

Das greift auch, wenn der Download in einem anderen Fenster noch läuft.

### Woher der Fortschritt kommt

![Offline-Bestand wird aktualisiert: Fortschritt in der Fußzeile](docs/bilder/download.png)

`setup.exe /download` meldet **nichts** — kein Fenster, keine Ausgabe auf der
Konsole, kein Rückkanal. Vom Deployment Tool ist also keine Prozentangabe zu
bekommen, egal wie man es aufruft.

Was sich beobachten lässt, ist das Ergebnis: Das Tool legt die Dateien unter
`…\Office\Data\<Version>` ab. Der Launcher misst dort im Sekundentakt den
**belegten Platz** — bewusst nicht die logische Dateigröße, denn eine vorab in
voller Größe angelegte Datei stünde sofort auf dem Endwert, obwohl real noch
nichts geschrieben ist.

Ob daraus ein Anteil in Prozent wird, hängt vom Fall ab:

| Fall | Anzeige |
| --- | --- |
| **Erstmalig laden** — der Zielordner ist leer | `1,8 GB von ca. 3,4 GB · 53 % · 12 MB/s · noch ca. 2 min` |
| **Bestand aktualisieren** — es wird etwas nachgeladen | `820 MB nachgeladen · 12 MB/s · seit 3 min` |
| **Reine Gegenprobe** — der Stand ist bereits aktuell | `Bestand wird geprüft · seit 12 s` |

Beim Aktualisieren zählt der **Zuwachs**, nicht der Inhalt des Ordners. Dort
liegen ja schon Gigabyte, bevor irgendetwas passiert ist — diese Zahl
anzuzeigen hieße, Arbeit zu melden, die gar nicht stattfand.

Der Grund für die Unterscheidung: Beim erstmaligen Laden wächst der Zielordner
ausschließlich durch das, was aus dem Netz kommt — der Anteil ist also
aussagekräftig. Beim Aktualisieren bildet das Deployment Tool die neue Fassung
größtenteils aus dem örtlichen Bestand. Der Ordner ist dadurch in Minuten
nahezu voll, während das Nachladen der Unterschiede und das Prüfen noch lange
laufen. Ein Balken daraus stünde sofort bei 99 % und bliebe dort hängen.

Die Vergleichsgröße für den ersten Fall liefert der gleiche Kanal unter der
**anderen Architektur** — `x32\Current` als Maß für `x64\Current`. Beide
enthalten dieselben Produkte in derselben Sprache und sind nahezu gleich groß.
Fehlt auch dieser Nachbar, gibt es keinen Anteil. Lieber keine Prozentangabe
als eine erfundene.

> Bei der **Installation** braucht es das alles nicht: Dort steht `Display
> Level="Full"` in den Konfigurationsdateien, und Office bringt sein eigenes
> Fortschrittsfenster mit.

### Alles auf einmal

**Alle Offline-Bestände aktualisieren oder runterladen** arbeitet sämtliche
Installationsbasen ab — beide Architekturen. Vorhandene Bestände werden
nachgezogen, leere komplett geladen.

Je Basis läuft dabei **ein** Durchlauf, nicht einer je Konfigurationsdatei:
Alle Produkte einer Basis kommen in eine gemeinsame Konfiguration (das
Deployment Tool erlaubt mehrere `<Product>`-Einträge in einem `<Add>`). Bei
acht XML-Dateien in `Current` ist das ein Aufruf statt acht — geladen wird
dieselbe Menge.

Die Rückfrage zeigt vorher je Basis, was passiert:

```
  x64\Current           (8 Produkte, 16.0.19426.20186 -> 16.0.20228.20190)
  x64\PerpetualVL2019   (2 Produkte, aktuell, wird nur geprüft)
  x32\PerpetualVL2021   (2 Produkte, wird komplett geladen)
```

Ist der Rechner offline oder fehlt die Auskunft von Microsoft, steht dort
*Stand online unbekannt, wird abgeglichen* — ob es etwas Neueres gibt, weiß
dann erst das Deployment Tool selbst.

Steht dabei eine Basis ganz ohne Dateien in der Liste, wird ausdrücklich
gewarnt — dort kommen mehrere Gigabyte zusammen. Abbrechen ist jederzeit
möglich; der gerade laufende Download wird noch zu Ende geführt.

### Alter Stand wird entfernt

Das Deployment Tool lässt die vorherige Version in `Office\Data` liegen — nach
ein paar Aktualisierungen sammeln sich dort schnell mehrere Gigabyte. Nach
einem erfolgreichen Download räumt der Launcher deshalb auf:

- entfernt werden **nur** Ordner mit einer *kleineren* Versionsnummer als der
  neuesten sowie die zugehörigen `v32_<Version>.cab` / `v64_<Version>.cab`
- `v32.cab`, `v64.cab` und alles Übrige bleiben unangetastet

Der freigewordene Platz steht im Protokoll. Abschaltbar über die Option
**Alte Stände löschen** (Umschalt-Knopf neben **Deployment Tool prüfen**).

---

## Warnung bei veraltetem Offline-Stand

Beim Start prüft der Launcher zuerst mit einer kurzen Anfrage, ob überhaupt
eine Internetverbindung besteht — gegen denselben Endpunkt, den auch Windows
für seine Netzwerkerkennung benutzt. Ist der in einem Firmennetz gesperrt,
wird ersatzweise `https://github.com` gefragt. Ist der Rechner offline, steht **eine**
Zeile im Protokoll und der Abgleich entfällt; es wird nicht für jede
Installationsbasis eine eigene Fehlermeldung erzeugt.

Besteht Verbindung, wird die Versionsübersicht von Microsoft geholt:

```
https://clients.config.office.net/releases/v1.0/OfficeReleases
```

Ein einziger Aufruf liefert alle Kanäle. Zugeordnet wird über die Kanalkennung
(`channelId`, z. B. `PerpetualVL2021`) **und** über die GUID in `cdnBaseUrl` —
die Zuordnung hält also auch, wenn Microsoft die Anzeigenamen ändert.

Ist die Online-Version höher als die der vorliegenden Offline-Dateien, erscheint
ein Warnband über der Liste und die betroffene Zeile wird gelb. Vor einer
Offline-Installation kommt zusätzlich eine Rückfrage — mit *Nein* lässt sich
abbrechen und stattdessen online installieren.

> **Nicht verwendbar:** `officecdn.microsoft.com/pr/<GUID>/Office/Data/VersionDescriptor.xml`
> klingt naheliegend, wird vom CDN aber mit **HTTP 400** beantwortet — dort
> werden nur `.cab`-Dateien ausgeliefert. Frühere Fassungen dieses Programms
> haben genau deshalb nie eine Auskunft bekommen.

---

## Nicht kompatibles Office entfernen

Vor jeder Installation sieht der Launcher nach, welches Office schon auf dem
Rechner liegt — in der Registry, ohne etwas anzufassen. Als **nicht kompatibel**
gilt:

| Art | Wann | Woran erkannt |
| --- | --- | --- |
| **MSI** (Office 2010 bis 2016, auch Visio und Project) | immer | Deinstallationseintrag über den *Office Setup Controller* |
| **Click-to-Run** | wenn Architektur oder Kanalfamilie nicht passen | `HKLM\SOFTWARE\Microsoft\Office\ClickToRun\Configuration` |

Bei MSI deckt sich das mit `<RemoveMSI/>`, das ohnehin in allen
Konfigurationsdateien des Pakets steht. Office 2007 wird bewusst nicht
erfasst: Das kann `<RemoveMSI/>` nicht entfernen, und eine Liste, die
„wird entfernt" verspricht, muss das auch halten.

Bei Click-to-Run zählt die ganze Installation, nicht das einzelne Produkt: Alle
Click-to-Run-Produkte eines Rechners teilen sich Version, Kanal und
Architektur. Ein Microsoft 365 in 32 Bit verhindert deshalb jedes Office in
64 Bit, und ein Office aus *Current* verträgt sich nicht mit einer
Volumenlizenz aus *PerpetualVL2021*. *Current*, *Monthly Enterprise*,
*Semi-Annual* und die Vorschaukanäle bilden dagegen eine Familie — die lassen
sich ineinander umstellen und gelten als passend.

![Rückfrage bei nicht kompatiblem Office: Entfernen, Behalten oder Abbrechen](docs/bilder/konflikt.png)

### Die Option

**Altes Office entfernen** — ein Umschalt-Knopf im Bereich *Paketordner & Modus*,
in der Zeile mit **Danach schließen**, **Alte Stände löschen** und den beiden
Knöpfen zum Deployment Tool. Eingeschaltet ist er blau mit Haken; der Tooltip
nennt den vollen Namen *Nicht kompatibles Office automatisch entfernen*.

| Knopf | Was passiert |
| --- | --- |
| **aus** (grau) | Wird etwas gefunden, kommt vorher eine Rückfrage mit der Liste: **Entfernen**, **Behalten** oder **Abbrechen**. |
| **an** (blau, ✓) | Keine Rückfrage — das Gefundene wird entfernt. Was entfernt wird, steht im Protokoll. |

Eine Abfrage **Installation starten** gibt es nicht: Der Klick auf
**Installieren** ist die Bestätigung. Ist alles kompatibel, startet die
Installation also sofort. Laufende Office-Programme werden dabei weiterhin
geschlossen (`FORCEAPPSHUTDOWN` aus der Vorlage).

Der Knopf ist bei jedem Start **aus**. Etwas, das ohne Rückfrage
Software deinstalliert, soll man bewusst einschalten — nicht unbemerkt vom
letzten Mal erben.

### Wie entfernt wird

- **Click-to-Run** in einem eigenen Durchlauf des Deployment Tools **vor** der
  Installation, mit `<Remove All="TRUE"/>`. Scheitert das Entfernen, wird gar
  nicht erst installiert — das Deployment Tool scheiterte sonst an genau dem
  Office, das nicht wegging.
- **MSI** übernimmt das Deployment Tool beim Installieren selbst: Die Kopie der
  Konfiguration bekommt `<RemoveMSI/>`, falls es in der Vorlage fehlt.

Wer bei der Rückfrage **Behalten** wählt, bekommt auch kein `<RemoveMSI/>` —
sonst räumte das Deployment Tool das MSI-Office trotzdem ab, nur weil die
Vorlage es vorsieht.

> Lässt sich die Registry nicht lesen, geht es weiter wie bisher. Die Prüfung
> ist eine Hilfe, keine Voraussetzung.

---

## Nach der Installation schließen

Mit **Danach schließen** (Umschalt-Knopf im Bereich *Paketordner & Modus*,
im Tooltip *Nach erfolgreicher Installation schließen*) beendet sich der
Launcher von selbst, sobald das Deployment Tool ohne Fehler fertig ist. Der
Knopf ist bei jedem Start eingeschaltet und lässt sich mit einem Klick
ausschalten.

Schlägt die Installation fehl, bleibt das Fenster in jedem Fall offen — dann
wird das Protokoll gebraucht.

Als gelungen gilt die Installation nicht schon wegen des Rückgabewerts 0: Das
Deployment Tool zeigt Fehler in seinem eigenen Fenster und endet danach mitunter
trotzdem „erfolgreich“. Deshalb sieht der Launcher anschließend in der Registry
nach, ob das Produkt eingetragen ist. Ist es das nicht, bleibt das Fenster offen
und meldet *Installation nicht bestätigt*. Genauso wird nach dem Entfernen
geprüft, ob das alte Office wirklich weg ist.

**Schließen während eines Vorgangs.** Arbeitet das Deployment Tool noch, fragt
der Launcher vor dem Schließen nach — sonst liefe ein Download unsichtbar im
Hintergrund weiter. *Offen lassen* ist die Vorgabe.

Das Protokoll geht dabei nicht verloren: Jede Zeile landet zusätzlich mit
Uhrzeit in `%LOCALAPPDATA%\OfficeInstall\Protokoll.txt` (ab etwa 1 MB wird die
Datei zu `Protokoll.alt.txt`, und eine neue beginnt).

---

## Systemanforderungen

| Anforderung | Details |
| --- | --- |
| **Betriebssystem** | Windows 10 oder Windows 11 |
| **Berechtigungen** | Administratorrechte — die UAC-Abfrage erfolgt automatisch beim Start (ersetzt den `Get_Admin`-Block der alten `start.bat`) |
| **setup.exe** | Das Office Deployment Tool holt OfficeInstall beim ersten Start selbst von Microsoft (Internet nötig); es darf auch schon im Ordner der Installationsbasis, im Architektur- oder im Paketordner liegen |
| **Internet** | Für Online-Installation, Deployment Tool und Updates. Offline-Installation und die eingebauten Vorlagen kommen ohne aus |
| **.NET** | Nicht erforderlich — die Laufzeit ist in der EXE enthalten |

---

## Nutzung

1. `OfficeInstall.exe` in einen eigenen Ordner legen — oder in den Ordner, in
   dem vorher die `start.bat` lag, also neben `x32` und `x64`.
2. EXE starten und die UAC-Abfrage mit **Ja** bestätigen. Fehlt noch etwas
   (Vorlagen, Deployment Tool), richtet sich der Ordner von selbst ein; danach
   wird er durchsucht.
3. **64 Bit** oder **32 Bit** wählen und den **Modus** festlegen. Darunter bei
   Bedarf **Altes Office entfernen**, **Danach schließen** und **Alte Stände
   löschen** ein- oder ausschalten (eingeschaltet: blau mit Haken). Neben der
   Suche bei Bedarf **Programme** und **Sprache** wählen.
4. Bei der gewünschten Zeile auf **Installieren** klicken — es geht ohne weitere
   Rückfrage los. Den Fortschritt zeigt das Installationsfenster von Microsoft;
   das Ergebnis steht danach im Protokoll.

### Offline-Dateien anlegen oder erneuern

Am einfachsten über die Schaltfläche **Offline laden / aktualisieren** an der
jeweiligen Zeile. Von Hand geht es weiterhin genauso:

```bat
cd x64\PerpetualVL2021
setup.exe /download configuration_Standard_2021.xml
```

Danach im Launcher auf **Erneut suchen** klicken — die Dateien werden sofort
erkannt.

---

## Technische Details

| | |
| --- | --- |
| **Sprache** | C# |
| **UI-Framework** | [Avalonia](https://avaloniaui.net/) 12.2 |
| **Zielplattform** | .NET 10, `win-x64`, Native AOT (eine EXE, ohne vorausgesetztes .NET) |
| **Installation** | `setup.exe /configure <Konfiguration>` des Office Deployment Tools |
| **Protokoll** | `%LOCALAPPDATA%\OfficeInstall\Protokoll.txt` — alles aus dem Protokollfenster, dazu abgefangene Fehler mit Aufrufstapel |
| **Abstürze** | Nur echte Abstürze landen in `%USERPROFILE%\Desktop\OfficeInstall_Absturz.log` (beginnt ab 1 MB neu) |

### Aufbau

```
Services/OfficeChannels.cs        die vier Installationsbasen samt CDN-Kennung
Services/OfficeProductNames.cs    Produktkennung -> Klartext
Services/OfficeConfiguration.cs   eine XML lesen, Kopien mit SourcePath/Version schreiben
Services/LegacyOfficeDownloads.cs Office 2013/2016: Adressen bauen, Browser öffnen
Services/OfficeCatalog.cs         Paketordner durchsuchen, setup.exe finden
Services/OfflineSource.cs         Office\Data erkennen und Version bestimmen
Services/OnlineVersionService.cs  Versionsübersicht von Microsoft auswerten
Services/ConnectivityService.cs   kurze Netzprüfung vor jedem Onlinezugriff
Services/InstallRunner.cs         Modus auflösen, Aufruf vorbereiten und starten
Services/InstalledOffice.cs       vorhandenes Office finden, Konflikte bestimmen
Services/EmbeddedTemplates.cs     eingebaute Vorlagen auflisten und auspacken
Services/TempWorkspace.cs         Arbeitsordner je Fenster unter %TEMP% anlegen und leeren
Services/UpdateService.cs         update.json abfragen, Programm und Konfigurationen einspielen
Services/SelfUpdate.cs            die neue EXE kopiert sich an die Stelle der alten
Services/DeploymentToolService.cs setup.exe finden, holen, entpacken und verteilen
Services/Browser.cs               Adressen nur über https und ohne Administratorrechte öffnen
Services/Authenticode.cs          Microsoft-Signatur einer geladenen Datei prüfen
Services/DownloadProgress.cs      Fortschritt beim Herunterladen aus dem Zielordner ablesen
Services/ActivityLog.cs           Protokoll als Datei unter %LOCALAPPDATA%
Services/AppInfo.cs               Versionsnummer aus der .csproj, Kennung für Webanfragen
Services/NativeDlls.cs            die Grafik-DLLs aus der EXE in den Temp-Ordner legen
Services/Neuerungen.cs            nach einem Update einmal zeigen, was neu ist
ViewModels/                       Zustand und Ablauf
Views/                            Fenster und Meldungen
```

### Selbst bauen

Voraussetzung ist das [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0),
für Native AOT zusätzlich die C++-Werkzeuge von Visual Studio
(„Desktopentwicklung mit C++“). Zum Laufen braucht die EXE nichts davon.

```powershell
.\build.ps1
```

Die fertige EXE liegt anschließend im Ordner `publish`.

**Native AOT:** Die EXE wird vorab komplett in Maschinencode übersetzt. Am
Skript-Launcher, der genauso aufgebaut ist, gemessen: 0,4 statt 1,8 s
bis zum fertigen Fenster und etwa halb so groß. Die Grafik-DLLs von Avalonia
stecken gepackt in der EXE (`Bauart.targets`) und werden beim Start in den
Temp-Ordner gelegt (`Services/NativeDlls.cs`) – es bleibt bei einer Datei.
`tests/Starttest.ps1` startet die fertige EXE einmal und prüft, ob das Fenster
erscheint; `build.yml` und `release.yml` rufen ihn auf.

| Parameter | Wirkung |
| --- | --- |
| `.\build.ps1` | Native AOT, wenn die C++-Werkzeuge da sind, sonst der Rückfall (Standard) |
| `.\build.ps1 -Mode aot` | Native AOT oder Abbruch – kein Rückfall |
| `.\build.ps1 -Mode selfcontained` | Ohne C++-Werkzeuge: EXE mit eingepacktem .NET, gekürzt und vorübersetzt |
| `.\build.ps1 -Mode framework` | Deutlich kleinere EXE, setzt .NET 10 Desktop Runtime voraus |
| `.\build.ps1 -Clean` | Vorher `bin/` und `obj/` löschen |
| `.\build.ps1 -Sign` | Signiert die EXE, um SmartScreen-Warnungen zu reduzieren |

---

## Was nicht übernommen wurde

Die alte `Batch\Onlinecheck.bat` hat per `aria2c.exe` eine Batch-Datei von
SharePoint geladen und **ungeprüft ausgeführt**, um das OfficeInstall-Paket
selbst zu aktualisieren. Das ist bewusst nicht mit übernommen: Eine kompilierte
Anwendung, die beliebigen heruntergeladenen Code ausführt, ist ein Einfallstor
und wird von Virenscannern zu Recht angefasst.

Der Stand aus `Versionscheck\Version.txt` wird weiterhin gelesen und in der
Kopfzeile als **Vorlagen-Stand** angezeigt (bis 1.5.1: *Paketstand*). Das ist die
Ausgabe der XML-Vorlagen — nicht die Office-Version; welche installiert wird,
steht bei jedem Eintrag in der Liste. An die Stelle des alten Mechanismus ist die
[Selbstaktualisierung](#selbstaktualisierung) getreten: Sie lädt nur die
veröffentlichte EXE bzw. `configs.zip`, prüft die SHA256-Summe und führt keinen
fremden Code aus.

`aria2c.exe` wird nicht mehr benötigt.

---

## Anpassen

**Eigene Varianten:** eine Vorlage unter eigenem Namen kopieren (etwa
`configuration_Pro_Plus_2021_ohne_Outlook.xml`) und darin `<ExcludeApp>`,
`<Language>` oder ein `<Product ID="ProofingTools">` ergänzen. Sie erscheint als
eigene Zeile, und **Konfigurationen einspielen** lässt sie stehen. Für einmalige
Abweichungen genügt die [Auswahl neben der Suche](#programme-und-sprachen-wählen).

**Weitere Produkte:** einfach die passende XML-Datei in den Ordner der
Installationsbasis legen. Sie erscheint automatisch in der Liste. Ist die
Produktkennung in `Services/OfficeProductNames.cs` nicht hinterlegt, wird die
Kennung selbst angezeigt — eine Ergänzung dort macht daraus einen Klartextnamen.

**Weitere Installationsbasis:** in `Services/OfficeChannels.cs` ergänzen
(Ordnername plus CDN-Kennung des Kanals).

**Icon:** `Assets/app.ico` austauschen — aktuell liegt dort das Icon des
Windows DaSi Tool als Platzhalter.
