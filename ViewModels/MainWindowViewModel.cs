using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OfficeInstall.Services;
using OfficeInstall.Views;

namespace OfficeInstall.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private static string VersionString => AppInfo.Version;

    /// <summary>Zum Anzeigen - bei einer Beta mit Zusatz ("1.6.0 Beta 1").</summary>
    private static string DisplayVersion => AppInfo.DisplayVersion;

    private readonly object _logLock = new();
    private readonly StringBuilder _logBuffer = new();
    private bool _logUntouched = true;

    private OfficeCatalogResult _catalog = new();

    /// <summary>
    /// Breite der ersten Spalte im Protokoll. Wird beim Durchsuchen aus dem
    /// laengsten Namen einer Installationsbasis bestimmt, damit alle Zeilen
    /// buendig untereinander stehen. "x32\PerpetualVL2019" sind 19 Zeichen -
    /// das ist zugleich die untere Grenze, damit die Zeile zum Deployment Tool
    /// auch dann passt, wenn gar keine Basis gefunden wurde.
    /// </summary>
    private const int LogColumnMinimum = 19;

    private int _logColumn = LogColumnMinimum;

    /// <summary>
    /// true, sobald der Paketordner einmal durchsucht wurde. Ohne diese Sperre
    /// blitzt die Einrichtungshilfe bei jedem Start kurz auf, auch wenn alles
    /// vorhanden ist - die Liste ist in den ersten Millisekunden noch leer.
    /// </summary>
    private bool _scanned;

    /// <summary>
    /// true, waehrend "Alles Noetige einrichten" laeuft.
    ///
    /// Die einzelnen Vorgaenge beginnen mit "if (!UiEnabled) return;" - eine
    /// Sperre gegen Doppelklicks. Im Sammelbetrieb schaltet der erste Vorgang
    /// die Bedienung ab, und der zweite waere daran wortlos gescheitert. Genau
    /// das war der Fall: Es lief immer nur ein Schritt.
    /// </summary>
    private bool _batchSetup;
    private CancellationTokenSource? _scanCts;
    // Roh gespeichert und erst in AppSubtitle uebersetzt - sonst blieb der
    // Untertitel beim Sprachwechsel in der alten Sprache stehen.
    private (string Version, string Date)? _package;

    /// <summary>
    /// Online angebotene Version je Installationsbasis. Bewusst hier gehalten
    /// und nicht aus der Anzeigeliste abgeleitet: Die Liste zeigt immer nur eine
    /// Architektur, sodass beim Umschalten sonst die Angaben der anderen
    /// verlorengingen - dann blieb eine veraltete 32-Bit-Zeile faelschlich gruen.
    /// </summary>
    private readonly Dictionary<string, Version> _onlineVersions = new(StringComparer.OrdinalIgnoreCase);

    public MainWindowViewModel()
    {
        var lang = SystemHelpers.GetWindowsLanguage();
        Localizer.I.Lang = lang == "en" ? AppLang.En : AppLang.De;
        _isEnglish = lang == "en";
        _selectedLanguageIndex = _isEnglish ? 1 : 0;

        _isLightTheme = SystemHelpers.IsWindowsLightTheme();
        var app = Avalonia.Application.Current;
        if (app is not null)
            app.RequestedThemeVariant = _isLightTheme
                ? Avalonia.Styling.ThemeVariant.Light
                : Avalonia.Styling.ThemeVariant.Dark;

        // Startordner = Ordner der EXE, dort liegen x32 und x64 daneben.
        _rootFolder = SystemHelpers.GetApplicationDirectory();

        // Standard: die Architektur des laufenden Windows.
        _isX64 = Environment.Is64BitOperatingSystem;

        InitChoices();

        _logBuffer.Append(InitialLogText());
        LogText = _logBuffer.ToString();
        ActivityLog.Append($"===== OfficeInstall {DisplayVersion} gestartet in {_rootFolder} =====");

        // Reste abgestuerzter oder abgewuergter Fenster entfernen. Ein
        // gleichzeitig laufendes zweites Fenster behaelt seinen Ordner.
        _ = Task.Run(() => TempWorkspace.ClearStale());

        // Ist der letzte Austausch gescheitert, laeuft hier noch die alte
        // Fassung. Den Grund melden, statt still beim alten Stand zu bleiben.
        if (SelfUpdate.TakeFailure() is { } updateFehler)
        {
            Log(Tr($"[FEHLER] Das letzte Update ließ sich nicht einspielen: {updateFehler}",
                   $"[ERROR] The last update could not be applied: {updateFehler}"));
            Dispatcher.UIThread.Post(async () =>
            {
                if (ActiveWindow is { } fenster)
                    await MessageBox.ShowInfo(fenster,
                        Tr("Update nicht eingespielt", "Update not applied"),
                        Tr($"Das letzte Update ließ sich nicht einspielen:\n\n{updateFehler}\n\n" +
                           "Es läuft weiterhin die bisherige Fassung. Ein neuer Versuch ist oben über " +
                           "\"Programm aktualisieren\" möglich.",
                           $"The last update could not be applied:\n\n{updateFehler}\n\n" +
                           "The previous version is still running. You can try again via " +
                           "\"Update program\" at the top."));
            }, DispatcherPriority.Background);
        }

        // Frisch aktualisiert? VOR dem Aufraeumen darunter: Den Merker legt die
        // alte Fassung in den Arbeitsordner des Updates. Fassungen bis 1.6.0
        // schreiben noch keinen - bei ihnen liegt die eingespielte EXE noch
        // frisch dort.
        _neuNachUpdate = Neuerungen.FrischAktualisiert(VersionString, out _vorherigeFassung,
            () => Neuerungen.FrischGeladen(Path.Combine(UpdateService.WorkFolder, "OfficeInstall.exe"), VersionString));

        // Die heruntergeladene EXE eines Updates wird nach dem Austausch nicht
        // mehr gebraucht. Im Hintergrund, weil sie Augenblicke nach dem
        // Neustart noch gesperrt sein kann - dann eben beim naechsten Mal.
        _ = Task.Run(UpdateService.CleanUp);

        // Unabhaengig vom Paketordner - diese Liste steht fest.
        RebuildLegacyEntries();

        _ = Scan();
    }

    // ------------------------------------------------------------ Zustand

    public ObservableCollection<OfficeEntryViewModel> Entries { get; } = new();

    [ObservableProperty] private string _logText = "";
    [ObservableProperty] private string _rootFolder = "";
    [ObservableProperty] private bool _uiEnabled = true;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _busyText = "";

    /// <summary>Zeile unter dem Balken: geladene Menge, Tempo, Restzeit.</summary>
    [ObservableProperty] private string _progressText = "";

    /// <summary>Anteil in Prozent. Nur wirksam, wenn <see cref="ProgressKnown"/> gilt.</summary>
    [ObservableProperty] private double _progressValue;

    /// <summary>
    /// true, wenn es eine Vergleichsgroesse gibt und der Balken deshalb einen
    /// echten Anteil zeigen kann. Sonst laeuft er unbestimmt weiter - beim
    /// allerersten Download ist schlicht nicht bekannt, wie viel kommt.
    /// </summary>
    [ObservableProperty] private bool _progressKnown;
    [ObservableProperty] private string _scanStatus = "";
    [ObservableProperty] private bool _isLightTheme;
    [ObservableProperty] private string _warningText = "";

    /// <summary>Kurzfassung fuer die Ueberschrift der Produktliste.</summary>
    [ObservableProperty] private string _warningShort = "";

    [ObservableProperty] private bool _warningVisible;

    /// <summary>true, wenn die Netzpruefung keine Verbindung gefunden hat.</summary>
    [ObservableProperty] private bool _isOffline;

    partial void OnIsOfflineChanged(bool value)
    {
        OnPropertyChanged(nameof(OdtStatusText));
        OnPropertyChanged(nameof(OdtStatusBrush));
    }

    /// <summary>Suchbegriff über der Produktliste.</summary>
    [ObservableProperty] private string _searchText = "";

    partial void OnSearchTextChanged(string value) => RebuildEntries();

    [RelayCommand]
    private void ClearSearch() => SearchText = "";

    // ---- Deployment Tool ----

    [ObservableProperty] private Version? _odtLocalVersion;
    [ObservableProperty] private Version? _odtOnlineVersion;

    partial void OnOdtLocalVersionChanged(Version? value) => RefreshOdtLabels();
    partial void OnOdtOnlineVersionChanged(Version? value) => RefreshOdtLabels();

    private void RefreshOdtLabels()
    {
        OnPropertyChanged(nameof(OdtStatusText));
        OnPropertyChanged(nameof(OdtStatusBrush));
        OnPropertyChanged(nameof(BtnOdtUpdate));
        RefreshSetupState();
    }

    public bool OdtNeedsUpdate => DeploymentToolService.NeedsUpdate(OdtLocalVersion, OdtOnlineVersion);

    public string OdtStatusText
    {
        get
        {
            if (OdtLocalVersion is not null && IsOffline)
                return Tr($"Deployment Tool: {OdtLocalVersion} (Rechner offline - kein Abgleich)",
                          $"Deployment tool: {OdtLocalVersion} (computer offline - no comparison)");

            if (OdtLocalVersion is null && OdtOnlineVersion is null)
                return Tr("Deployment Tool: keine setup.exe im Paket gefunden",
                          "Deployment tool: no setup.exe found in the package");

            if (OdtLocalVersion is null)
                return Tr($"Deployment Tool: nicht vorhanden - online steht {OdtOnlineVersion} bereit",
                          $"Deployment tool: missing - {OdtOnlineVersion} is available online");

            if (OdtOnlineVersion is null)
                return Tr($"Deployment Tool: {OdtLocalVersion} (keine Auskunft von Microsoft)",
                          $"Deployment tool: {OdtLocalVersion} (no answer from Microsoft)");

            return OdtNeedsUpdate
                ? Tr($"Deployment Tool: {OdtLocalVersion} - online gibt es bereits {OdtOnlineVersion}",
                     $"Deployment tool: {OdtLocalVersion} - {OdtOnlineVersion} is already available online")
                : Tr($"Deployment Tool: {OdtLocalVersion} - aktueller Stand",
                     $"Deployment tool: {OdtLocalVersion} - up to date");
        }
    }

    public Avalonia.Media.IBrush OdtStatusBrush
    {
        get
        {
            if (OdtLocalVersion is null) return HexBrush("#E03131");   // rot
            if (OdtNeedsUpdate) return HexBrush("#F1A100");            // gelb
            return HexBrush("#40C057");                                // gruen
        }
    }

    private static Avalonia.Media.IBrush HexBrush(string hex)
        => new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(hex));

    public string BtnOdtUpdate => OdtLocalVersion is null
        ? Tr("Deployment Tool laden", "Download deployment tool")
        : OdtNeedsUpdate
            ? Tr("Deployment Tool aktualisieren", "Update deployment tool")
            : Tr("Deployment Tool prüfen", "Check deployment tool");

    partial void OnUiEnabledChanged(bool value)
    {
        foreach (var entry in Entries) entry.ParentEnabled = value;
        RefreshSetupState();
    }

    partial void OnRootFolderChanged(string value) => _ = Scan();

    // ---- Architektur ----

    [ObservableProperty] private bool _isX64 = true;

    public bool IsX86
    {
        get => !IsX64;
        set { if (value) IsX64 = false; }
    }

    partial void OnIsX64Changed(bool value)
    {
        OnPropertyChanged(nameof(IsX86));
        RebuildEntries();
    }

    public int SelectedEdition => IsX64 ? 64 : 32;

    // ---- Installationsmodus ----

    /// <summary>0 = Automatik, 1 = Online, 2 = Offline.</summary>
    [ObservableProperty] private int _modeIndex;

    public bool IsAutomaticMode
    {
        get => ModeIndex == 0;
        set { if (value) ModeIndex = 0; }
    }

    public bool IsOnlineMode
    {
        get => ModeIndex == 1;
        set { if (value) ModeIndex = 1; }
    }

    public bool IsOfflineMode
    {
        get => ModeIndex == 2;
        set { if (value) ModeIndex = 2; }
    }

    public InstallMode SelectedMode => ModeIndex switch
    {
        1 => InstallMode.Online,
        2 => InstallMode.Offline,
        _ => InstallMode.Automatic
    };

    partial void OnModeIndexChanged(int value)
    {
        OnPropertyChanged(nameof(IsAutomaticMode));
        OnPropertyChanged(nameof(IsOnlineMode));
        OnPropertyChanged(nameof(IsOfflineMode));
        OnPropertyChanged(nameof(ModeHint));
    }

    public string ModeHint => SelectedMode switch
    {
        InstallMode.Online => Tr("Immer aus dem Internet - vorliegende Dateien bleiben unberührt.",
                                 "Always from the internet - local files are left untouched."),
        InstallMode.Offline => Tr("Nur aus dem Paketordner - ohne vorliegende Dateien wird abgebrochen.",
                                  "Only from the package folder - cancels if no local files are present."),
        // Der zweite Satz beginnt ausdruecklich in einer eigenen Zeile. Ohne
        // diesen festen Umbruch bricht der Text irgendwo mitten im ersten Satz
        // um - je nach Fensterbreite an einer anderen Stelle.
        _ => Tr("Das Programm greift zunächst auf die lokalen Installationsdaten zu.\n" +
                "Sollten diese nicht verfügbar sein, werden sie aus dem Internet heruntergeladen.",
                "The program first uses the local installation files.\n" +
                "If they are not available, they are downloaded from the internet.")
    };

    // ---- Nicht kompatibles Office ----

    /// <summary>
    /// An: Office, das sich mit der gewaehlten Installation nicht vertraegt
    /// (MSI und Click-to-Run), wird vorher ohne Rueckfrage entfernt.
    /// Aus: Wird solches Office gefunden, fragt das Programm nach.
    /// Eine Abfrage "Installation starten" gibt es in keinem Fall - der Klick
    /// auf "Installieren" ist die Bestaetigung.
    ///
    /// Bewusst nicht gespeichert und beim Start immer aus: Ein Schalter, der
    /// ohne Rueckfrage Software deinstalliert, soll man jedes Mal bewusst
    /// einschalten - nicht unbemerkt vom letzten Mal erben.
    /// </summary>
    [ObservableProperty] private bool _removeIncompatibleOffice;

    /// <summary>
    /// An: Nach einer fehlerfreien Installation beendet sich OfficeInstall.
    /// Schlaegt sie fehl, bleibt das Fenster offen - dann wird das Protokoll
    /// gebraucht. Beim Start immer an; abschalten laesst sie sich jederzeit.
    /// </summary>
    [ObservableProperty] private bool _closeAfterInstall = true;

    // ------------------------------------------------------------ Sprache

    [ObservableProperty] private bool _isEnglish;
    [ObservableProperty] private int _selectedLanguageIndex;

    public List<string> Languages { get; } = new() { "Deutsch", "English" };

    partial void OnSelectedLanguageIndexChanged(int value) => IsEnglish = value == 1;

    partial void OnIsEnglishChanged(bool value)
    {
        Localizer.I.Lang = value ? AppLang.En : AppLang.De;
        if (SelectedLanguageIndex != (value ? 1 : 0)) SelectedLanguageIndex = value ? 1 : 0;

        OnPropertyChanged(string.Empty);
        UpdateWarning();   // der Hinweis ueber der Liste ist ein gespeicherter Text
        RefreshChoiceTexts();
        foreach (var entry in Entries) entry.RefreshTexts();
        foreach (var entry in LegacyEntries) entry.RefreshTexts();

        lock (_logLock)
        {
            if (_logUntouched)
            {
                _logBuffer.Clear();
                _logBuffer.Append(InitialLogText());
                var snapshot = _logBuffer.ToString();
                Dispatcher.UIThread.Post(() => LogText = snapshot);
            }
        }
    }

    private static string Tr(string de, string en) => Loc.Tr(de, en);

    // ------------------------------------------------------------ Neuerungen

    private readonly bool _neuNachUpdate;
    private readonly string? _vorherigeFassung;

    /// <summary>
    /// Zeigt beim ersten Start nach einem Update einmal, was neu ist.
    /// </summary>
    public async Task ZeigeNeuerungenNachUpdate()
    {
        try
        {
            if (!_neuNachUpdate) return;

            Log(_vorherigeFassung is null
                ? Tr($"Aktualisiert auf Version {DisplayVersion}.", $"Updated to version {DisplayVersion}.")
                : Tr($"Aktualisiert von Version {_vorherigeFassung} auf {DisplayVersion}.",
                     $"Updated from version {_vorherigeFassung} to {DisplayVersion}."));

            var neues = Neuerungen.Seit(_vorherigeFassung, VersionString);
            if (neues.Count > 0 && ActiveWindow is { } window)
                await NeuerungenDialog.Show(window, VersionString, _vorherigeFassung, neues);
        }
        catch (Exception ex)
        {
            // Eine Beigabe - sie darf das Programm nie aufhalten.
            ActivityLog.Error("ZeigeNeuerungenNachUpdate", ex);
        }
    }

    // ------------------------------------------------------------ Beschriftungen

    public string WindowTitle    => $"OfficeInstall {DisplayVersion}";
    public string AppSubtitle    => _package is { } paket
        ? Tr($"Vorlagen-Stand {paket.Version} vom {paket.Date}", $"Templates edition {paket.Version} from {paket.Date}")
        : Tr("Microsoft Office installieren - online oder aus vorliegenden Dateien",
             "Install Microsoft Office - online or from local files");

    /// <summary>
    /// Frueher hiess es "Paketstand" - und wurde fuer die Office-Version
    /// gehalten. Gemeint ist nur die Ausgabe der XML-Vorlagen.
    /// </summary>
    public string? AppSubtitleTip => _package is not null
        ? Tr("Ausgabe der XML-Vorlagen (Versionscheck\\Version.txt) - nicht die Office-Version.\n" +
             "Sie steigt, wenn neue Vorlagen über \"Konfigurationen einspielen\" kommen. " +
             "Welche Office-Version installiert wird, steht bei jedem Eintrag in der Liste.",
             "Edition of the XML templates (Versionscheck\\Version.txt) - not the Office version.\n" +
             "It goes up when new templates arrive via \"Apply configurations\". " +
             "Which Office version gets installed is shown for each entry in the list.")
        : null;

    public string SectionSource  => Tr("Paketordner & Modus", "Package folder & mode");
    public string SectionProducts=> Tr("Verfügbare Installationen", "Available installations");
    public string SectionLegacy  => Tr("Ältere Fassungen: Office 2013 und 2016 - nur Download",
                                       "Older releases: Office 2013 and 2016 - download only");
    public string LegacyHint     => Tr("Diese Fassungen lassen sich nicht über das Deployment Tool ausrollen. " +
                                       "Der Download öffnet den Standardbrowser; die Datei landet dort, wo der " +
                                       "Browser sie ablegt - im Paketordner wird nichts gespeichert.",
                                       "These releases cannot be deployed with the Deployment Tool. The download " +
                                       "opens the default browser; the file goes wherever the browser puts it - " +
                                       "nothing is stored in the package folder.");
    public string LabelFolder    => Tr("Paketordner:", "Package folder:");
    public string BtnRescan      => Tr("Erneut suchen", "Search again");
    public string BtnResetFolder => Tr("Ordner der EXE", "Folder of the EXE");
    public string BtnExit        => Tr("Beenden", "Exit");
    public string SearchHint     => Tr("Suchen: Name, Jahr, Basis oder Dateiname …",
                                       "Search: name, year, base or file name …");
    public string BtnClearSearch => Tr("Suche leeren", "Clear search");
    public string BtnOdtPage     => Tr("Downloadseite", "Download page");
    public string BtnUpdateAll   => Tr("Alle Offline-Bestände aktualisieren oder runterladen",
                                       "Update or download all offline sets");
    public string BtnCancelBatch => Tr("Abbrechen", "Cancel");
    // Die drei Optionen sind Umschalt-Knoepfe in der Zeile des Deployment
    // Tools - die Beschriftung muss deshalb kurz sein. Der volle Name und was
    // ein- und ausgeschaltet bedeutet, steht im Tooltip.
    public string OptCleanup     => Tr("Alte Stände löschen", "Delete old builds");
    public string OptCleanupHint => Tr(
        "Alten Stand nach dem Update löschen\n" +
        "Eingeschaltet (blau): Nach einem erfolgreichen Download werden ältere Versionsordner aus " +
        "Office\\Data entfernt. v32.cab und v64.cab bleiben erhalten.\n" +
        "Ausgeschaltet: Alte Stände bleiben liegen.",
        "Delete the previous build after updating\n" +
        "On (blue): After a successful download, older version folders are removed from Office\\Data. " +
        "v32.cab and v64.cab are kept.\n" +
        "Off: Old builds are kept.");
    public string OptRemoveIncompatible => Tr("Altes Office entfernen", "Remove old Office");
    public string OptRemoveIncompatibleHint => Tr(
        "Nicht kompatibles Office automatisch entfernen\n" +
        "Eingeschaltet (blau): Office, das sich mit der gewählten Installation nicht verträgt, wird ohne " +
        "Rückfrage entfernt - MSI-Fassungen (Office 2010 bis 2016) und Click-to-Run mit anderer " +
        "Architektur oder anderem Kanal.\n" +
        "Ausgeschaltet: Wird solches Office gefunden, fragt das Programm vorher nach. " +
        "Beim Start immer ausgeschaltet.",
        "Remove incompatible Office automatically\n" +
        "On (blue): Office that is incompatible with the selected installation is removed without asking - " +
        "MSI releases (Office 2010 to 2016) and Click-to-Run with a different architecture or channel.\n" +
        "Off: If such Office is found, the program asks first. Always off at startup.");
    public string OptCloseAfterInstall => Tr("Danach schließen", "Close when done");
    public string OptCloseAfterInstallHint => Tr(
        "Nach erfolgreicher Installation schließen\n" +
        "Eingeschaltet (blau): Ist die Installation ohne Fehler durchgelaufen, beendet sich OfficeInstall " +
        "von selbst.\n" +
        "Ausgeschaltet oder bei einem Fehler bleibt das Fenster offen - das Protokoll zeigt, was passiert ist.",
        "Close after a successful installation\n" +
        "On (blue): Once the installation has finished without errors, OfficeInstall closes by itself.\n" +
        "When off, or if it fails, the window stays open - the log shows what happened.");
    public string BtnClearLog    => Tr("Log leeren", "Clear log");
    public string LogTitle       => Tr("Aktivitäts-Protokoll", "Activity log");
    public string TabX64         => Tr("64 Bit", "64-bit");
    public string TabX86         => Tr("32 Bit", "32-bit");
    public string TabAutomatic   => Tr("Automatisch", "Automatic");
    public string TabOnline      => Tr("Online", "Online");
    public string TabOffline     => Tr("Offline", "Offline");
    public string ThemeIcon      => IsLightTheme ? "☀" : "☽";

    /// <summary>
    /// Vorbelegung des Protokolls. Bewusst leer: Die erste Zeile schreibt die
    /// Suche selbst, und die nennt auch gleich den Ordner - eine Ankuendigung
    /// davor waere nur eine zweite Zeile mit derselben Aussage.
    /// </summary>
    private static string InitialLogText() => "";

    // ------------------------------------------------------------ Protokoll

    private void Log(string text)
    {
        // Auch in die Datei - das Fenster schliesst sich nach der Installation
        // oft von selbst, dann waere das Protokoll sonst verloren.
        ActivityLog.Append(text);

        string snapshot;
        lock (_logLock)
        {
            _logUntouched = false;
            _logBuffer.Append(text).Append("\r\n");
            if (_logBuffer.Length > 40000)
            {
                var keep = _logBuffer.ToString(_logBuffer.Length - 30000, 30000);
                _logBuffer.Clear();
                _logBuffer.Append(Tr("... [LOG GEKUERZT] ...\r\n", "... [LOG TRUNCATED] ...\r\n")).Append(keep);
            }
            snapshot = _logBuffer.ToString();
        }
        Dispatcher.UIThread.Post(() => LogText = snapshot);
    }

    [RelayCommand]
    private void ClearLog()
    {
        lock (_logLock)
        {
            _logBuffer.Clear();
            _logBuffer.Append(InitialLogText());
            _logUntouched = true;
            LogText = _logBuffer.ToString();
        }
    }

    // ------------------------------------------------------------ Suche

    /// <summary>
    /// Durchsucht den Paketordner und baut die Liste der installierbaren
    /// Varianten auf. Danach wird im Hintergrund die Online-Version je Basis
    /// abgefragt.
    /// </summary>
    [RelayCommand]
    private async Task Scan()
    {
        _scanCts?.Cancel();
        var cts = new CancellationTokenSource();
        _scanCts = cts;

        var root = RootFolder;
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
        {
            Log(Tr($"[FEHLER] Paketordner nicht gefunden: {root}", $"[ERROR] Package folder not found: {root}"));
            Entries.Clear();
            return;
        }

        UiEnabled = false;
        IsBusy = true;
        BusyText = Tr("Paketordner wird durchsucht...", "Scanning the package folder...");
        Log(Tr($"Durchsuche {root} ...", $"Scanning {root} ..."));

        try
        {
            _catalog = await Task.Run(() => OfficeCatalog.Scan(root), cts.Token);
            if (cts.Token.IsCancellationRequested) return;

            _package = OfficeCatalog.ReadPackageVersion(root);
            OnPropertyChanged(nameof(AppSubtitle));
            OnPropertyChanged(nameof(AppSubtitleTip));
            if (_catalog.Entries.Count > 0)
                ApplyTemplateLanguages(_catalog.Entries.Select(e => e.Configuration.Language));

            if (_catalog.Entries.Count == 0)
            {
                Log(Tr("Noch keine Konfigurationsdateien in diesem Ordner.",
                       "No configuration files in this folder yet."));
            }
            else
            {
                // Sortiert wie die Liste darunter: neuestes Office zuerst.
                // Alphabetisch nach dem Ordnernamen stuende 2019 vor 2024.
                var groups = _catalog.Entries
                    .GroupBy(e => $"{e.Configuration.ArchitectureFolderName}\\{e.ChannelFolderName}")
                    .OrderBy(g => g.First().Configuration.ArchitectureFolderName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(g => g.First().Channel?.SortOrder ?? 99)
                    .ToList();

                // Alle Namen auf dieselbe Breite bringen. Das Protokoll ist in
                // einer Festbreitenschrift gesetzt, dadurch stehen Anzahl,
                // Version und Groesse untereinander statt versetzt - und jede
                // Zeile beginnt sichtbar an derselben Stelle.
                _logColumn = Math.Max(LogColumnMinimum, groups.Max(g => g.Key.Length));

                foreach (var group in groups)
                {
                    // Bewusst knapp gehalten: Die Zeile soll in die schmale
                    // Protokollspalte passen, ohne umzubrechen - sonst wirkt
                    // ein sauberer Durchlauf doppelt so lang, wie er ist.
                    var offline = group.First().Offline;
                    var unfertig = offline.DownloadPending
                        ? Tr("Download unvollständig", "download incomplete")
                        : null;
                    var offlineNote = offline.Available
                        ? $"{offline.LatestVersion} · {OfflineSource.FormatBytes(offline.SizeInBytes)}" +
                          (unfertig is null ? "" : $" · {unfertig}")
                        : unfertig
                          ?? (offline.Versions.Count > 0 && !offline.HasMatchingCab
                              ? Tr("offline unvollständig (Cab-Datei fehlt)", "offline incomplete (cab file missing)")
                              : Tr("offline nichts vorhanden", "nothing offline"));
                    Log($"  {group.Key.PadRight(_logColumn)}  {group.Count()} XML · {offlineNote}");
                }
            }

            foreach (var empty in _catalog.EmptyBases)
                Log(Tr($"  {empty.PadRight(_logColumn)}  [-] keine XML-Datei",
                       $"  {empty.PadRight(_logColumn)}  [-] no XML file"));

            // Ein Kanal, der nicht zum Ordner passt, laesst die Installation
            // scheitern ("This product can't be installed on the selected
            // update channel"). Das Programm setzt zwar den Ordner durch -
            // gemeldet wird es trotzdem, damit die Vorlage berichtigt wird.
            foreach (var entry in _catalog.Entries)
            {
                if (entry.Configuration.IsBroken) continue;

                var folder = entry.Channel?.FolderName ?? entry.ChannelFolderName;
                if (OfficeConfiguration.ChannelMatchesFolder(entry.Configuration.DeclaredChannel, folder))
                    continue;

                Log(Tr($"  [!] {entry.Configuration.FileName}: Channel=\"{entry.Configuration.DeclaredChannel}\" " +
                       $"passt nicht zum Ordner {folder} - es gilt der Ordner",
                       $"  [!] {entry.Configuration.FileName}: Channel=\"{entry.Configuration.DeclaredChannel}\" " +
                       $"does not match folder {folder} - the folder wins"));
            }

            _scanned = true;
            RebuildEntries();
            RefreshDeploymentToolVersion();
        }
        catch (OperationCanceledException)
        {
            // Eine neue Suche hat diese hier abgeloest.
        }
        catch (Exception ex)
        {
            ActivityLog.Error("Scan", ex);
            Log(Tr($"[FEHLER] Suche fehlgeschlagen: {ex.Message}", $"[ERROR] Search failed: {ex.Message}"));
        }
        finally
        {
            if (!cts.Token.IsCancellationRequested)
            {
                IsBusy = false;
                BusyText = "";
                UiEnabled = true;
            }
        }

        // Bewusst mit eigener Absicherung: Dieser Aufruf stand frueher hinter
        // dem try und war damit ungeschuetzt. Loest eine neue Suche die
        // laufende ab, bricht der Abgleich mit einer OperationCanceledException
        // ab - die flog dann bis in den Befehl hinauf und beendete das
        // Programm. Ein abgeloester Abgleich ist aber voellig normal.
        try
        {
            await CheckOnlineVersions(cts.Token);
        }
        catch (OperationCanceledException)
        {
            // Eine neue Suche hat diese hier abgeloest.
        }
        catch (Exception ex)
        {
            ActivityLog.Error("Scan/CheckOnlineVersions", ex);
            Log(Tr($"[FEHLER] Abgleich fehlgeschlagen: {ex.Message}",
                   $"[ERROR] Version check failed: {ex.Message}"));
        }

        // Nur die EXE und sonst nichts? Dann richtet sie sich selbst ein.
        // Erst hier, nach dem Abgleich: Dann ist bekannt, ob Internet da ist.
        if (!cts.Token.IsCancellationRequested)
        {
            try { await AutoSetupIfNeeded(root); }
            catch (Exception ex)
            {
                ActivityLog.Error("Scan/AutoSetup", ex);
                Log(Tr($"[FEHLER] Einrichtung fehlgeschlagen: {ex.Message}",
                       $"[ERROR] Setup failed: {ex.Message}"));
            }
        }
    }

    /// <summary>
    /// Baut die angezeigte Liste neu auf - gefiltert nach gewaehlter
    /// Architektur und nach dem Suchbegriff.
    /// </summary>
    private void RebuildEntries()
    {
        var all = _catalog.ForArchitecture(SelectedEdition).ToList();
        var visible = all.Where(e => OfficeCatalog.Matches(e, SearchText)).ToList();

        Entries.Clear();
        // Sortiert wird nach der OFFICE-GENERATION, nicht nach der
        // Installationsbasis: Microsoft 365, dann 2024, 2021, 2019.
        //
        // Das ist bewusst so herum. Ein Office 2024 steckt sowohl in der Basis
        // "Current" (Retail: Home, Home und Business) als auch in
        // "PerpetualVL2024" (Volumenlizenz: Standard, Pro Plus). Wer nach
        // "Office 2024" sucht, will alle vier Zeilen beieinander sehen - und
        // nicht die Retail-Fassungen oben und die Volumenlizenzen sieben
        // Zeilen weiter unten.
        //
        // Innerhalb einer Generation staffelt die Ausstattung von klein nach
        // gross: Home und Student, Home und Business, Pro Plus, Standard.
        // Alphabetisch stuende "Home und Business" vor "Home und Student" -
        // also die groessere Ausstattung vor der kleineren.
        foreach (var entry in visible
                     .OrderByDescending(e => OfficeProductNames.ReleaseYear(
                         e.Configuration.ProductId, e.DisplayName))
                     .ThenBy(e => OfficeProductNames.EditionRank(
                         e.Configuration.ProductId, e.DisplayName))
                     .ThenBy(e => e.Channel?.SortOrder ?? 99)
                     .ThenBy(e => e.DisplayName, StringComparer.OrdinalIgnoreCase))
        {
            var viewModel = new OfficeEntryViewModel(entry, InstallEntryAsync, DownloadOfflineAsync)
            {
                ParentEnabled = UiEnabled
            };

            if (entry.Channel is not null && _onlineVersions.TryGetValue(entry.Channel.FolderName, out var online))
                viewModel.OnlineVersion = online;

            Entries.Add(viewModel);
        }

        // Nur waehrend einer Suche, und kurz: Das steht im Suchfeld rechts,
        // der Suchbegriff selbst ist links daneben zu lesen.
        ScanStatus = string.IsNullOrWhiteSpace(SearchText)
            ? ""
            : Tr($"{visible.Count} von {all.Count}", $"{visible.Count} of {all.Count}");

        UpdateWarning();
        RebuildLegacyEntries();
        RefreshSetupState();
    }

    // ------------------------------------------------------------ Ältere Fassungen

    /// <summary>
    /// Office 2013 und 2016. Bewusst eine eigene Liste: Diese Fassungen werden
    /// weder installiert noch auf Aktualisierungen geprueft - es gibt nur den
    /// Download ueber den Standardbrowser.
    /// </summary>
    public ObservableCollection<LegacyEntryViewModel> LegacyEntries { get; } = new();

    /// <summary>true, wenn nach dem Suchbegriff noch alte Fassungen uebrig sind.</summary>
    public bool HasLegacyEntries => LegacyEntries.Count > 0;

    public string LegacyHeader => Tr($"{SectionLegacy}  ({LegacyEntries.Count})",
                                     $"{SectionLegacy}  ({LegacyEntries.Count})");

    private void RebuildLegacyEntries()
    {
        LegacyEntries.Clear();

        foreach (var release in LegacyOfficeReleases.All)
        {
            if (!LegacyOfficeReleases.Matches(release, SearchText)) continue;
            LegacyEntries.Add(new LegacyEntryViewModel(release, OpenLegacyDownload, SelectedEdition));
        }

        OnPropertyChanged(nameof(HasLegacyEntries));
        OnPropertyChanged(nameof(LegacyHeader));
    }

    /// <summary>
    /// Oeffnet die Downloadadresse im Standardbrowser.
    ///
    /// Ausdruecklich NICHT selbst herunterladen: Der Browser bringt
    /// Fortschrittsanzeige, Wiederaufnahme nach Abbruch und die vom Benutzer
    /// eingestellte Zuordnung mit - und legt die Datei in seinem eigenen
    /// Zielordner ab. Der Paketordner bleibt unberuehrt.
    /// </summary>
    private void OpenLegacyDownload(LegacyEntryViewModel entry, LegacyDownloadKind kind)
    {
        var url = entry.Release.Url(kind, SelectedEdition);

        var what = kind == LegacyDownloadKind.Image
            ? Tr("Sicherungsmedium (.img, enthält 32 und 64 Bit)",
                 "backup media (.img, contains 32-bit and 64-bit)")
            : Tr($"Online-Installer {SelectedEdition} Bit", $"online installer {SelectedEdition}-bit");

        Log(Tr($"{entry.Title}: {what} wird im Browser geöffnet.",
               $"{entry.Title}: opening {what} in the browser."));
        Log($"  {url}");

        if (Browser.Open(url))
        {
            Log(Tr("  Der Download läuft im Browser - die Datei landet in dessen Zielordner, " +
                   "nicht im Paketordner.",
                   "  The download runs in the browser - the file goes to its download folder, " +
                   "not into the package folder."));
        }
        else
        {
            Log(Tr("  [FEHLER] Es konnte kein Browser gestartet werden. Adresse von Hand kopieren.",
                   "  [ERROR] No browser could be started. Please copy the address manually."));
        }
    }

    /// <summary>Liest die Version der im Paket vorhandenen setup.exe.</summary>
    private void RefreshDeploymentToolVersion()
    {
        var setup = _catalog.Entries.Select(e => e.SetupExecutable).FirstOrDefault(p => p is not null)
                    ?? DeploymentToolService.DeploymentTargets(RootFolder).FirstOrDefault(File.Exists);

        OdtLocalVersion = DeploymentToolService.ReadFileVersion(setup);

        if (OdtLocalVersion is null)
        {
            Log(Tr($"  {"Deployment Tool".PadRight(_logColumn)}  [!] keine setup.exe im Paket gefunden",
                   $"  {"Deployment Tool".PadRight(_logColumn)}  [!] no setup.exe found in the package"));
        }
        else
        {
            // Nur den Teil des Pfades zeigen, der nicht ohnehin schon in der
            // Kopfzeile steht - die vollstaendige Angabe sprengt die Spalte.
            // Frueher "." + Rest - bei einem Paketordner mit Trenner am Ende
            // ergab das ".setup.exe" bzw. ".x64\Current\setup.exe".
            var shown = setup!;
            var relative = Path.GetRelativePath(Path.GetFullPath(RootFolder), shown);
            if (!relative.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(relative))
                shown = "." + Path.DirectorySeparatorChar + relative;

            Log($"  {"Deployment Tool".PadRight(_logColumn)}  {OdtLocalVersion} · {shown}");
        }
    }

    /// <summary>
    /// Gleicht den vorliegenden Stand mit dem ab, was Microsoft derzeit
    /// anbietet - Office je Installationsbasis und das Deployment Tool.
    ///
    /// Vorgeschaltet ist eine kurze Netzpruefung: Ist der Rechner offline,
    /// steht genau eine Zeile im Protokoll statt einer Fehlermeldung je Basis.
    /// </summary>
    private async Task CheckOnlineVersions(CancellationToken ct)
    {
        var channels = _catalog.Entries
            .Where(e => e.Channel is not null)
            .Select(e => (Channel: e.Channel!, e.ClientEdition))
            .Distinct()
            .ToList();

        // --- 1. Ueberhaupt am Netz? ---
        if (!await ConnectivityService.IsOnlineAsync(ct))
        {
            IsOffline = true;
            Log(Tr("Der Rechner ist offline - der Abgleich mit Microsoft wird übersprungen.",
                   "The computer is offline - the comparison with Microsoft is skipped."));
            return;
        }

        IsOffline = false;

        // --- 2. Versionsübersicht holen (ein Aufruf für alle Basen) ---
        // Erst danach wird protokolliert: So steht bei einem sauberen Durchlauf
        // genau eine Zeile da statt einer Ankuendigung plus Ergebnis.
        var releases = await OnlineVersionService.GetReleasesAsync(ct);

        if (!releases.Success)
        {
            Log(Tr($"[FEHLER] Keine Auskunft von Microsoft - {releases.Error}",
                   $"[ERROR] No answer from Microsoft - {releases.Error}"));
        }
        else
        {
            // Gemeldet wird nur, was der Aufmerksamkeit bedarf: ein neuerer
            // Stand oder ein Fehler. Ist alles in Ordnung, bleibt es bei einer
            // einzigen Zusammenfassung - frueher stand hier eine Zeile je Basis
            // und Architektur, also bis zu acht Zeilen ohne Aussage.
            var checkedCount = 0;
            var reported = 0;

            foreach (var (channel, edition) in channels)
            {
                if (ct.IsCancellationRequested) return;

                checkedCount++;

                var online = releases.For(channel);
                if (online is null)
                {
                    reported++;
                    Log(Tr($"  [-] {channel.FolderName}: in der Übersicht nicht enthalten",
                           $"  [-] {channel.FolderName}: not contained in the overview"));
                    continue;
                }

                // Für ALLE Architekturen merken, nicht nur für die angezeigte.
                _onlineVersions[channel.FolderName] = online;
                ApplyOnlineVersions();

                var local = _catalog.Entries.FirstOrDefault(e =>
                    e.Channel?.FolderName == channel.FolderName && e.ClientEdition == edition)?.Offline;

                if (local?.Available == true && local.LatestVersion is not null && online > local.LatestVersion)
                {
                    reported++;
                    Log(Tr($"  [!] {channel.FolderName} ({edition} Bit): offline {local.LatestVersion} · online {online}",
                           $"  [!] {channel.FolderName} ({edition}-bit): offline {local.LatestVersion} · online {online}"));
                }
            }

            // Ohne Bestaende gibt es nichts zu vergleichen - "alles aktuell
            // (0 Bestaende)" waere eine Zeile ohne Aussage.
            if (reported == 0 && checkedCount > 0)
            {
                Log(Tr($"Abgleich mit Microsoft: alles aktuell ({checkedCount} Bestände).",
                       $"Comparison with Microsoft: everything up to date ({checkedCount} sets)."));
            }
        }

        // --- 3. Deployment Tool ---
        var release = await DeploymentToolService.ResolveLatestAsync(RootFolder, ct);
        OdtOnlineVersion = release?.Version;

        if (release is null)
        {
            Log(Tr("  [-] Keine Auskunft zum Deployment Tool.",
                   "  [-] No information about the deployment tool."));
        }
        else if (OdtNeedsUpdate)
        {
            Log(Tr($"  [!] Deployment Tool: {OdtLocalVersion?.ToString() ?? "keins"} · online {release.Version}",
                   $"  [!] Deployment tool: {OdtLocalVersion?.ToString() ?? "none"} · online {release.Version}"));
        }

        // --- 4. Eigener Stand: Programm und Konfigurationen ---
        await CheckOwnUpdates(ct);

        UpdateWarning();
    }

    // ------------------------------------------------------------ Selbstaktualisierung

    private UpdateManifest? _manifest;

    /// <summary>Zeile ueber der Produktliste - nur sichtbar, wenn es etwas gibt.</summary>
    [ObservableProperty] private bool _selfUpdateVisible;

    [ObservableProperty] private string _selfUpdateText = "";

    [ObservableProperty] private bool _programUpdateAvailable;

    [ObservableProperty] private bool _configsUpdateAvailable;

    public string BtnUpdateProgram => Tr("Programm aktualisieren", "Update program");
    public string BtnUpdateConfigs => Tr("Konfigurationen einspielen", "Apply configurations");
    public string BtnUpdateNotes   => Tr("Was ist neu?", "What's new?");

    /// <summary>Vorlagen-Stand aus Versionscheck\Version.txt, oder null.</summary>
    private string? LocalConfigVersion => OfficeCatalog.ReadPackageVersion(RootFolder)?.Version;

    /// <summary>
    /// Fragt update.json ab und meldet, ob es ein neueres Programm oder neuere
    /// Konfigurationsdateien gibt. Heruntergeladen wird hier noch nichts - das
    /// geschieht erst auf ausdrueckliche Zustimmung.
    /// </summary>
    private async Task CheckOwnUpdates(CancellationToken ct)
    {
        var url = UpdateService.ResolveManifestUrl(RootFolder);

        UpdateManifest manifest;
        try
        {
            manifest = await UpdateService.FetchAsync(url, ct);
        }
        catch (OperationCanceledException)
        {
            // Abgeloest oder abgebrochen - kein Grund, irgendetwas zu melden.
            return;
        }

        _manifest = manifest;

        if (!manifest.Success)
        {
            Log(Tr($"  [-] Kein eigener Versionsabgleich möglich: {manifest.Error}",
                   $"  [-] Own version check not possible: {manifest.Error}"));
            return;
        }

        ProgramUpdateAvailable = manifest.Program.IsUsable
                                 && UpdateService.IsProgramNewer(VersionString, manifest.Program.Version,
                                                                 AppInfo.IsPrerelease);

        var localConfigs = LocalConfigVersion;
        ConfigsUpdateAvailable = manifest.Configs.IsUsable
                                 && UpdateService.IsConfigsNewer(localConfigs, manifest.Configs.Version);

        var teile = new List<string>();
        if (ProgramUpdateAvailable)
            teile.Add(Tr($"Programm {manifest.Program.Version} (hier {DisplayVersion})",
                         $"program {manifest.Program.Version} (here {DisplayVersion})"));
        if (ConfigsUpdateAvailable)
            teile.Add(Tr($"Konfigurationen {manifest.Configs.Version} (hier {localConfigs ?? "?"})",
                         $"configurations {manifest.Configs.Version} (here {localConfigs ?? "?"})"));

        SelfUpdateVisible = teile.Count > 0;
        SelfUpdateText = teile.Count > 0
            ? Tr($"Neu verfügbar: {string.Join(" · ", teile)}", $"Available: {string.Join(" · ", teile)}")
            : "";

        foreach (var teil in teile) Log($"  [!] {teil}");

        // Ohne hinterlegte Veröffentlichung kann Schritt 1 nichts laden.
        RefreshSetupState();
    }

    /// <summary>Laedt die neue EXE, prueft ihre Pruefsumme und tauscht sie aus.</summary>
    [RelayCommand]
    private async Task UpdateProgram()
    {
        if (!UiEnabled || _manifest is null) return;
        var window = ActiveWindow;
        var entry = _manifest.Program;

        try
        {
            UiEnabled = false;

            var current = Environment.ProcessPath;
            if (string.IsNullOrEmpty(current))
            {
                Log(Tr("[FEHLER] Der eigene Programmpfad ließ sich nicht ermitteln.",
                       "[ERROR] Could not determine own program path."));
                return;
            }

            if (window is not null)
            {
                var frage = Tr(
                    $"Version {entry.Version} herunterladen und die laufende Fassung {DisplayVersion} ersetzen?\n\n" +
                    $"Datei: {current}\n\n" +
                    "Das Programm wird dabei beendet und danach neu gestartet.",
                    $"Download version {entry.Version} and replace the running {DisplayVersion}?\n\n" +
                    $"File: {current}\n\n" +
                    "The program will close and restart afterwards.");

                if (!await MessageBox.ShowYesNo(window, Tr("Programm aktualisieren", "Update program"), frage))
                {
                    Log(Tr("Abgebrochen.", "Cancelled."));
                    return;
                }
            }

            IsBusy = true;
            BusyText = Tr($"Version {entry.Version} wird geladen...", $"Downloading version {entry.Version}...");

            var target = Path.Combine(UpdateService.WorkFolder, "OfficeInstall.exe");
            var result = await UpdateService.DownloadAsync(entry.Url, entry.Sha256, target, CancellationToken.None);

            if (!result.Success)
            {
                Log(Tr($"[FEHLER] Download fehlgeschlagen: {result.Error}",
                       $"[ERROR] Download failed: {result.Error}"));
                if (window is not null)
                    await MessageBox.ShowInfo(window, Tr("Download fehlgeschlagen", "Download failed"),
                                              result.Error ?? "");
                return;
            }

            Log(Tr($"Version {entry.Version} geladen ({OfflineSource.FormatBytes(result.Bytes)}), Prüfsumme stimmt.",
                   $"Version {entry.Version} downloaded ({OfflineSource.FormatBytes(result.Bytes)}), checksum matches."));

            // Daran erkennt die neue Fassung beim ersten Start, dass sie gerade
            // eingespielt wurde - und zeigt einmal, was neu ist.
            Neuerungen.MerkeVorher(VersionString);

            // Die neue Fassung tauscht sich selbst ein, sobald diese hier
            // beendet ist - siehe SelfUpdate.
            SelfUpdate.StartSwapVerified(target, entry.Sha256, current, Environment.ProcessId);

            Log(Tr("Das Programm wird jetzt beendet und ersetzt.",
                   "The program will now close and be replaced."));

            // Der Austausch wartet auf das Ende dieses Fensters - hier darf
            // die Rueckfrage "es laeuft noch ein Vorgang" nicht dazwischenkommen.
            CloseWithoutAsking = true;
            window?.Close();
        }
        catch (Exception ex)
        {
            ActivityLog.Error("UpdateProgram", ex);
            Log(Tr($"[FEHLER] {ex.Message}", $"[ERROR] {ex.Message}"));
            if (window is not null)
                await MessageBox.ShowInfo(window, Tr("Update fehlgeschlagen", "Update failed"),
                    Tr($"Die neue Fassung ließ sich nicht starten:\n\n{ex.Message}\n\n" +
                       "Es läuft weiterhin die bisherige Fassung.",
                       $"The new version could not be started:\n\n{ex.Message}\n\n" +
                       "The previous version keeps running."));
        }
        finally
        {
            IsBusy = false;
            BusyText = "";
            UiEnabled = true;
        }
    }

    /// <summary>Laedt configs.zip und spielt die XML-Dateien in den Paketordner ein.</summary>
    [RelayCommand]
    private async Task UpdateConfigs()
    {
        if (!UiEnabled && !_batchSetup) return;
        if (_manifest is null) return;
        var window = ActiveWindow;
        var entry = _manifest.Configs;

        try
        {
            UiEnabled = false;

            if (window is not null)
            {
                var frage = Tr(
                    $"Konfigurationsstand {entry.Version} vom {entry.Date} einspielen?\n\n" +
                    $"Ziel: {RootFolder}\n\n" +
                    "Ersetzt werden ausschließlich die XML-Dateien unter x32 und x64.\n" +
                    "Der Offline-Bestand (Office\\Data) wird nicht angefasst.",
                    $"Apply configuration build {entry.Version} from {entry.Date}?\n\n" +
                    $"Target: {RootFolder}\n\n" +
                    "Only the XML files under x32 and x64 are replaced.\n" +
                    "The offline files (Office\\Data) are left untouched.");

                if (!await MessageBox.ShowYesNo(window, Tr("Konfigurationen einspielen", "Apply configurations"), frage))
                {
                    Log(Tr("Abgebrochen.", "Cancelled."));
                    return;
                }
            }

            IsBusy = true;
            BusyText = Tr("Konfigurationen werden geladen...", "Downloading configurations...");

            var target = Path.Combine(UpdateService.WorkFolder, "configs.zip");
            var result = await UpdateService.DownloadAsync(entry.Url, entry.Sha256, target, CancellationToken.None);

            if (!result.Success)
            {
                Log(Tr($"[FEHLER] Download fehlgeschlagen: {result.Error}",
                       $"[ERROR] Download failed: {result.Error}"));
                if (window is not null)
                    await MessageBox.ShowInfo(window, Tr("Download fehlgeschlagen", "Download failed"),
                                              result.Error ?? "");
                return;
            }

            var applied = await Task.Run(() => UpdateService.ApplyConfigs(target, RootFolder));

            if (!applied.Success)
            {
                Log(Tr($"[FEHLER] Einspielen fehlgeschlagen: {applied.Error}",
                       $"[ERROR] Applying failed: {applied.Error}"));
                if (window is not null)
                    await MessageBox.ShowInfo(window, Tr("Einspielen fehlgeschlagen", "Applying failed"),
                                              applied.Error ?? "");
                return;
            }

            Log(Tr($"Konfigurationsstand {entry.Version} eingespielt: {applied.Written} Datei(en)" +
                   (applied.Skipped > 0 ? $", {applied.Skipped} übergangen" : "") + ".",
                   $"Configuration build {entry.Version} applied: {applied.Written} file(s)" +
                   (applied.Skipped > 0 ? $", {applied.Skipped} skipped" : "") + "."));

            UpdateService.CleanUp();
            ConfigsUpdateAvailable = false;
            SelfUpdateVisible = ProgramUpdateAvailable;

            UiEnabled = true;
            await Scan();
        }
        catch (Exception ex)
        {
            ActivityLog.Error("UpdateConfigs", ex);
            Log(Tr($"[FEHLER] {ex.Message}", $"[ERROR] {ex.Message}"));
        }
        finally
        {
            IsBusy = false;
            BusyText = "";
            UiEnabled = true;
        }
    }

    /// <summary>Oeffnet die Seite zur Veroeffentlichung im Browser.</summary>
    [RelayCommand]
    private void OpenUpdateNotes()
    {
        var url = ProgramUpdateAvailable ? _manifest?.Program.Notes : _manifest?.Configs.Notes;
        if (!string.IsNullOrWhiteSpace(url)) Browser.Open(url);
    }

    // ------------------------------------------------------------ Einrichtungshilfe

    /// <summary>
    /// Beim ersten Start liegt neben der EXE noch nichts: keine
    /// Konfigurationsdateien, kein Deployment Tool. Frueher stand dann nur eine
    /// leere Liste da und im Protokoll "Keine Konfigurationsdateien gefunden" -
    /// ohne einen Hinweis, was jetzt zu tun ist.
    ///
    /// Deshalb tritt an die Stelle der leeren Liste eine kurze Anleitung mit
    /// genau den Schaltflaechen, die es braucht. Sobald beides vorhanden ist,
    /// verschwindet sie von selbst.
    /// </summary>
    public bool HasConfigs => _catalog.Entries.Count > 0;

    public bool HasOdt => OdtLocalVersion is not null;

    public bool HasOffline => _catalog.Entries.Any(e => e.Offline.Available);

    /// <summary>true, solange das Noetigste fehlt.</summary>
    public bool SetupVisible => _scanned && (!HasConfigs || !HasOdt);

    /// <summary>true, wenn zu den Konfigurationen eine Veroeffentlichung hinterlegt ist.</summary>
    public bool ConfigsDownloadPossible => _manifest?.Configs.IsUsable == true;

    private static System.Reflection.Assembly OwnAssembly => typeof(MainWindowViewModel).Assembly;

    /// <summary>
    /// true, wenn die EXE die Vorlagen selbst mitbringt (siehe
    /// <see cref="EmbeddedTemplates"/>). Dann klappt Schritt 1 immer - ohne
    /// Internet und ohne hinterlegte Veroeffentlichung.
    /// </summary>
    public bool TemplatesBuiltIn => EmbeddedTemplates.IsAvailable(OwnAssembly);

    /// <summary>Kann Schritt 1 ohne Zutun gelingen?</summary>
    private bool TemplatesObtainable => TemplatesBuiltIn || ConfigsDownloadPossible;

    public string SetupTitle => Tr("Erste Schritte", "Getting started");

    public string SetupIntro => !HasConfigs && !HasOdt
        ? Tr("In diesem Ordner liegt noch nichts. Beides holt das Programm selbst - " +
             "danach ist es einsatzbereit.",
             "This folder is still empty. The program fetches both itself - after that it is ready.")
        : Tr("Es fehlt noch eine Kleinigkeit:", "One thing is still missing:");

    // ---- Schritt 1: Konfigurationsdateien ----

    public bool Step1Done => HasConfigs;
    public string Step1Icon => Step1Done ? "✔" : "1";
    public IBrush Step1Brush => StepBrush(Step1Done);

    public string Step1Title => Tr("Konfigurationsdateien", "Configuration files");

    public string Step1Hint => Step1Done
        ? Tr($"{_catalog.Entries.Count} Vorlagen vorhanden.",
             $"{_catalog.Entries.Count} templates present.")
        : TemplatesBuiltIn
            ? Tr($"{EmbeddedTemplates.Count(OwnAssembly)} Vorlagen stecken in OfficeInstall selbst" +
                 (EmbeddedTemplates.ReadVersion(OwnAssembly) is { } eingebaut ? $" (Stand {eingebaut.Version})" : "") +
                 " - sie werden direkt ausgepackt, ohne Internet.",
                 $"{EmbeddedTemplates.Count(OwnAssembly)} templates are built into OfficeInstall" +
                 (EmbeddedTemplates.ReadVersion(OwnAssembly) is { } builtIn ? $" (build {builtIn.Version})" : "") +
                 " - they are unpacked right away, without internet.")
        : ConfigsDownloadPossible
            ? Tr($"Vorlagen für Office und Microsoft 365 - Stand {_manifest!.Configs.Version}, " +
                 "wenige Kilobyte.",
                 $"Templates for Office and Microsoft 365 - build {_manifest!.Configs.Version}, a few kilobytes.")
            : Tr("Noch keine Veröffentlichung hinterlegt - die Vorlagen lassen sich von Hand " +
                 "neben die EXE legen (Ordner x32 und x64).",
                 "No release available yet - the templates can be placed next to the EXE by hand " +
                 "(folders x32 and x64).");

    public string Step1Button => TemplatesBuiltIn
        ? Tr("Auspacken", "Unpack")
        : ConfigsDownloadPossible
            ? Tr("Vorlagen laden", "Get templates")
            : Tr("Seite öffnen", "Open page");

    // Bewusst auch ohne hinterlegte Veroeffentlichung bedienbar: Dann fuehrt
    // die Schaltflaeche zur Uebersicht, statt grau und ohne Erklaerung
    // dazustehen.
    public bool Step1Enabled => UiEnabled && !Step1Done;

    /// <summary>
    /// Packt die eingebauten Vorlagen aus. Bringt die EXE keine mit, werden
    /// sie aus der Veroeffentlichung geholt - oder es oeffnet sich die
    /// Uebersicht, wenn dazu noch nichts veroeffentlicht wurde.
    /// </summary>
    [RelayCommand]
    private async Task Step1()
    {
        if (TemplatesBuiltIn)
        {
            await UnpackBuiltInTemplates();
            return;
        }

        if (ConfigsDownloadPossible)
        {
            await UpdateConfigs();
            return;
        }

        Log(Tr("Zu den Konfigurationsdateien ist noch keine Veröffentlichung hinterlegt - " +
               "die Übersicht wird im Browser geöffnet.",
               "No release is available for the configuration files - opening the overview in the browser."));
        Browser.Open(UpdateService.ReleasesPageUrl);
    }

    // ---- Schritt 2: Deployment Tool ----

    public bool Step2Done => HasOdt;
    public string Step2Icon => Step2Done ? "✔" : "2";
    public IBrush Step2Brush => StepBrush(Step2Done);

    public string Step2Title => Tr("Office Deployment Tool", "Office Deployment Tool");

    public string Step2Hint => Step2Done
        ? Tr($"setup.exe {OdtLocalVersion} vorhanden.", $"setup.exe {OdtLocalVersion} present.")
        : Tr("Die setup.exe von Microsoft - ohne sie lässt sich nichts installieren. " +
             "Wird direkt vom Microsoft Download Center geholt.",
             "Microsoft's setup.exe - nothing can be installed without it. " +
             "Fetched directly from the Microsoft Download Center.");

    public string Step2Button => Tr("Tool laden", "Get the tool");
    public bool Step2Enabled => UiEnabled && !Step2Done;

    // ---- Schritt 3: Offline-Bestand (freiwillig) ----

    public bool Step3Done => HasOffline;
    public string Step3Icon => Step3Done ? "✔" : "3";
    public IBrush Step3Brush => StepBrush(Step3Done);

    public string Step3Title => Tr("Offline-Bestand (kann warten)", "Offline files (can wait)");

    public string Step3Hint => Step3Done
        ? Tr("Quelldateien vorhanden - Installation ohne Internet möglich.",
             "Source files present - installation without internet is possible.")
        : Tr("Mehrere Gigabyte. Nur nötig, wenn ohne Internetverbindung installiert werden soll. " +
             "Ohne diesen Schritt läuft die Installation online.",
             "Several gigabytes. Only needed for installing without an internet connection. " +
             "Without this step the installation runs online.");

    public string Step3Button => Tr("Später laden", "Get it later");
    public bool Step3Enabled => UiEnabled && Step1Done && Step2Done;

    private static IBrush StepBrush(bool done)
        => new SolidColorBrush(Color.Parse(done ? "#40C057" : "#7AA2F7"));

    public string BtnSetupAll => Tr("Alles Nötige einrichten", "Set up everything needed");

    // Nur anbieten, wenn es auch von allein klappen kann.
    public bool SetupAllEnabled =>
        UiEnabled && ((!Step1Done && TemplatesObtainable) || !Step2Done);

    /// <summary>
    /// Warnung, wenn die EXE an einem Ort liegt, der offensichtlich nur
    /// zwischengelagert ist. Dorthin gehoert kein Paketordner - beim naechsten
    /// Aufraeumen waere alles weg.
    /// </summary>
    public bool SetupFolderNoteVisible => IsTemporaryFolder(RootFolder);

    public string SetupFolderNote => Tr(
        "Hinweis: Das Programm liegt gerade in einem Ordner, der nur zum Zwischenlagern gedacht ist. " +
        "Lege die EXE besser dorthin, wo das Paket dauerhaft bleiben soll - die Vorlagen und der " +
        "Offline-Bestand landen daneben.",
        "Note: the program is currently in a folder meant only for temporary storage. Better move the " +
        "EXE to where the package should live permanently - templates and offline files go next to it.");

    /// <summary>Downloads, Desktop, Papierkorb, %TEMP% und Ähnliches.</summary>
    private static bool IsTemporaryFolder(string folder)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(folder)) return false;
            var full = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar);

            var verdaechtig = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                Path.GetTempPath(),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")
            };

            if (verdaechtig
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => Path.GetFullPath(p).TrimEnd(Path.DirectorySeparatorChar))
                .Any(p => string.Equals(full, p, StringComparison.OrdinalIgnoreCase)))
                return true;

            // In %TEMP% zaehlt auch jeder Unterordner: Wer die EXE direkt aus
            // dem ZIP im Explorer startet, landet in %TEMP%\Temp1_xyz.zip\ -
            // und dieser Ordner verschwindet beim Schliessen des Archivs.
            var temp = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar)
                       + Path.DirectorySeparatorChar;
            return full.StartsWith(temp, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    /// <summary>Meldet der Oberflaeche, dass sich der Einrichtungsstand geaendert hat.</summary>
    private void RefreshSetupState()
    {
        foreach (var name in new[]
                 {
                     nameof(HasConfigs), nameof(HasOdt), nameof(HasOffline),
                     nameof(SetupVisible), nameof(SetupIntro), nameof(ConfigsDownloadPossible),
                     nameof(Step1Done), nameof(Step1Icon), nameof(Step1Brush), nameof(Step1Hint),
                     nameof(Step1Enabled), nameof(Step1Button),
                     nameof(Step2Done), nameof(Step2Icon), nameof(Step2Brush), nameof(Step2Hint), nameof(Step2Enabled),
                     nameof(Step3Done), nameof(Step3Icon), nameof(Step3Brush), nameof(Step3Hint), nameof(Step3Enabled),
                     nameof(SetupAllEnabled), nameof(SetupFolderNoteVisible),
                     nameof(EmptySearchVisible), nameof(EmptySearchText)
                 })
        {
            OnPropertyChanged(name);
        }
    }

    /// <summary>Erledigt der Reihe nach, was noch fehlt.</summary>
    [RelayCommand]
    private async Task SetupAll()
    {
        if (!UiEnabled || _batchSetup) return;
        await RunSetup(automatic: false);
    }

    /// <summary>
    /// Ordner, in denen die automatische Einrichtung in diesem Lauf schon
    /// versucht wurde. Pro Ordner genau einmal: Schlaegt etwas fehl, soll
    /// nicht jede weitere Suche es erneut versuchen.
    /// </summary>
    private readonly HashSet<string> _autoSetupTried = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Erster Start mit nichts als der EXE: Vorlagen auspacken und das
    /// Deployment Tool holen - ohne dass jemand "Erste Schritte" verstehen
    /// und durchklicken muss.
    ///
    /// Nicht in Downloads, auf dem Desktop, in Dokumente oder %TEMP%: Dort
    /// landeten x32, x64, Versionscheck und setup.exe lose zwischen allem
    /// anderen. Dann bleibt die Einrichtungshilfe mit ihrem Hinweis stehen,
    /// und ein Klick auf "Alles Nötige einrichten" erledigt es.
    /// </summary>
    private async Task AutoSetupIfNeeded(string root)
    {
        if (!_scanned || (HasConfigs && HasOdt)) return;
        if (!string.Equals(root, RootFolder, StringComparison.OrdinalIgnoreCase)) return;
        if (!_autoSetupTried.Add(Path.GetFullPath(root))) return;

        if (IsTemporaryFolder(root))
        {
            Log(Tr("Die Einrichtung startet hier nicht von selbst - dieser Ordner ist nur zum Zwischenlagern. " +
                   "Am besten die EXE in einen eigenen Ordner legen; sonst \"Alles Nötige einrichten\" klicken.",
                   "Setup does not start by itself here - this folder is only for temporary storage. " +
                   "Best move the EXE into a folder of its own; otherwise click \"Set up everything needed\"."));
            return;
        }

        if (!UiEnabled || _batchSetup) return;
        await RunSetup(automatic: true);
    }

    /// <summary>
    /// Die Einrichtung selbst - von Hand ueber "Alles Nötige einrichten" oder
    /// automatisch beim ersten Start.
    ///
    /// Automatisch wird ohne Internet kein Fenster geoeffnet: Das Deployment
    /// Tool bleibt dann einfach als offener Schritt in der Einrichtungshilfe
    /// stehen, bis wieder Verbindung besteht.
    /// </summary>
    private async Task RunSetup(bool automatic)
    {
        try
        {
            _batchSetup = true;

            Log("");
            Log("=========================================");
            Log(automatic
                ? Tr("Erste Einrichtung: OfficeInstall richtet den Ordner selbst ein.",
                     "First-time setup: OfficeInstall sets up the folder by itself.")
                : Tr("Einrichtung: die fehlenden Schritte werden nacheinander erledigt.",
                     "Setup: the missing steps are done one after another."));

            // ---- Schritt 1: Vorlagen ----
            if (Step1Done)
            {
                Log(Tr("  Schritt 1 übersprungen - die Vorlagen sind bereits vorhanden.",
                       "  Step 1 skipped - the templates are already present."));
            }
            else if (TemplatesBuiltIn)
            {
                await UnpackBuiltInTemplates();
            }
            else if (ConfigsDownloadPossible)
            {
                await UpdateConfigs();
            }
            else
            {
                Log(Tr("  [!] Schritt 1 nicht möglich - diese EXE bringt keine Vorlagen mit, und zu den " +
                       "Konfigurationsdateien ist keine Veröffentlichung hinterlegt.",
                       "  [!] Step 1 not possible - this EXE has no built-in templates and no release is " +
                       "available for the configuration files."));
            }

            // ---- Schritt 2: Deployment Tool ----
            // Der Zustand wird hier neu bewertet: Schritt 1 hat den Paketordner
            // veraendert und damit unter Umstaenden auch eine setup.exe gebracht.
            if (Step2Done)
            {
                Log(Tr($"  Schritt 2 übersprungen - setup.exe {OdtLocalVersion} ist bereits vorhanden.",
                       $"  Step 2 skipped - setup.exe {OdtLocalVersion} is already present."));
            }
            else if (automatic && !await ConnectivityService.IsOnlineAsync())
            {
                IsOffline = true;
                Log(Tr("  [!] Kein Internet - das Deployment Tool kommt, sobald wieder Verbindung besteht " +
                       "(\"Tool laden\").",
                       "  [!] No internet - the deployment tool follows once a connection is available " +
                       "(\"Get the tool\")."));
            }
            else
            {
                await UpdateDeploymentTool();
            }

            // ---- Ergebnis ----
            if (Step1Done && Step2Done)
            {
                Log(Tr("Einrichtung abgeschlossen - die Installationen stehen jetzt in der Liste.",
                       "Setup complete - the installations are now listed."));
            }
            else
            {
                var fehlt = new List<string>();
                if (!Step1Done) fehlt.Add(Tr("Vorlagen", "templates"));
                if (!Step2Done) fehlt.Add(Tr("Deployment Tool", "deployment tool"));

                Log(Tr($"[!] Es fehlt weiterhin: {string.Join(" und ", fehlt)}.",
                       $"[!] Still missing: {string.Join(" and ", fehlt)}."));
            }
        }
        finally
        {
            _batchSetup = false;
            UiEnabled = true;
            RefreshSetupState();
        }
    }

    /// <summary>
    /// Packt die in die EXE eingebauten Vorlagen in den Paketordner aus und
    /// sucht danach neu. Braucht kein Internet und fragt nicht nach: Es wird
    /// nur geschrieben, was im Ordner noch fehlt bzw. aus der EXE stammt -
    /// der Offline-Bestand bleibt unberuehrt.
    /// </summary>
    private async Task UnpackBuiltInTemplates()
    {
        var root = RootFolder;
        var stand = EmbeddedTemplates.ReadVersion(OwnAssembly);

        var result = await Task.Run(() => EmbeddedTemplates.Extract(OwnAssembly, root));

        if (!result.Success)
        {
            Log(Tr($"[FEHLER] Vorlagen ließen sich nicht auspacken: {result.Error}",
                   $"[ERROR] The templates could not be unpacked: {result.Error}"));
            if (ActiveWindow is { } window)
                await MessageBox.ShowInfo(window, Tr("Auspacken fehlgeschlagen", "Unpacking failed"),
                    Tr($"Die Vorlagen ließen sich nicht nach\n{root}\nschreiben.\n\n{result.Error}",
                       $"The templates could not be written to\n{root}\n\n{result.Error}"));
            return;
        }

        Log(Tr($"  Vorlagen{(stand is { } s1 ? $" (Stand {s1.Version})" : "")} ausgepackt: " +
               $"{result.Written} Datei(en) nach {root}.",
               $"  Templates{(stand is { } s2 ? $" (build {s2.Version})" : "")} unpacked: " +
               $"{result.Written} file(s) to {root}."));

        await Scan();
    }

    /// <summary>Hinweis anstelle einer leeren Liste, wenn die Suche nichts findet.</summary>
    public bool EmptySearchVisible => _scanned && HasConfigs && Entries.Count == 0;

    public string EmptySearchText => string.IsNullOrWhiteSpace(SearchText)
        ? Tr($"Für {SelectedEdition} Bit ist nichts vorhanden - bitte oben die andere Architektur wählen.",
             $"Nothing available for {SelectedEdition}-bit - please switch the architecture above.")
        : Tr($"Kein Treffer für \"{SearchText}\".", $"No match for \"{SearchText}\".");

    /// <summary>Traegt die gemerkten Online-Versionen in die angezeigten Zeilen ein.</summary>
    private void ApplyOnlineVersions()
    {
        foreach (var entry in Entries)
        {
            if (entry.Entry.Channel is null) continue;
            if (_onlineVersions.TryGetValue(entry.Entry.Channel.FolderName, out var online))
                entry.OnlineVersion = online;
        }
        UpdateWarning();
    }

    /// <summary>
    /// Setzt den Kurzhinweis in der Ueberschrift der Produktliste. Bewusst
    /// knapp gehalten - die ausfuehrliche Erklaerung steht als Kurzinfo daran
    /// und kostet keinen Platz.
    /// </summary>
    private void UpdateWarning()
    {
        var outdated = Entries.Where(e => e.IsOutdated)
            .Select(e => e.Entry.ChannelFolderName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (outdated.Count == 0)
        {
            WarningVisible = false;
            WarningText = "";
            WarningShort = "";
            return;
        }

        WarningShort = Tr($"Updates verfügbar: {string.Join(", ", outdated)}",
                          $"Updates available: {string.Join(", ", outdated)}");

        WarningText = Tr(
            $"Für {string.Join(", ", outdated)} gibt es online einen neueren Stand als in den Offline-Dateien. " +
            "Für eine aktuelle Installation entweder online installieren oder die Offline-Dateien über " +
            "\"Offline aktualisieren\" erneuern.",
            $"A newer build than the offline files is available online for {string.Join(", ", outdated)}. " +
            "Either install online or refresh the offline files using \"Update offline\".");
        WarningVisible = true;
    }

    // ------------------------------------------------------------ Installation

    private async Task InstallEntryAsync(OfficeEntryViewModel entry)
    {
        if (!UiEnabled) return;
        var window = ActiveWindow;

        // Erst NACH dem finally schliessen: Aufraeumen und Freigeben der
        // Oberflaeche sollen vorher durchgelaufen sein.
        var closeWhenDone = false;

        try
        {
            UiEnabled = false;
            Log("");
            Log("=========================================");
            Log(Tr($"{entry.Title} ({entry.Entry.ClientEdition} Bit, {entry.Entry.ChannelFolderName})",
                   $"{entry.Title} ({entry.Entry.ClientEdition}-bit, {entry.Entry.ChannelFolderName})"));

            if (!entry.Entry.CanInstall)
            {
                var reason = entry.Entry.SetupExecutable is null
                    ? Tr("Es wurde keine setup.exe gefunden. Sie gehört in den Ordner der Installationsbasis.",
                         "No setup.exe was found. It belongs in the folder of the installation base.")
                    : Tr($"Die Konfigurationsdatei ist nicht auswertbar: {entry.Entry.Configuration.ErrorMessage}",
                         $"The configuration file cannot be read: {entry.Entry.Configuration.ErrorMessage}");
                Log("[FEHLER] " + reason);
                if (window is not null)
                    await MessageBox.ShowInfo(window, Tr("Installation nicht möglich", "Cannot install"), reason);
                return;
            }

            // Programm- und Sprachauswahl einmal lesen - sie gilt fuer den
            // ganzen Durchlauf, auch wenn sie waehrenddessen geaendert wird.
            var customization = BuildCustomization();

            var mode = InstallRunner.ResolveMode(SelectedMode, entry.Entry.Offline);

            // --- Gewaehlte Sprachen fehlen im Offline-Bestand ---
            // Automatik installiert dann online (wie InstallRunner.Prepare) -
            // die Frage nach veralteten Offline-Dateien weiter unten passt
            // dann nicht. Ausdruecklich offline geht es gar nicht.
            var missingLanguages = mode == InstallMode.Offline
                ? InstallRunner.LanguagesMissingOffline(entry.Entry, customization)
                : Array.Empty<string>();
            if (missingLanguages.Count > 0)
            {
                if (SelectedMode == InstallMode.Offline)
                {
                    var message = InstallRunner.MissingLanguagesMessage(entry.Entry, missingLanguages);
                    Log(Tr($"[FEHLER] Offline fehlen die Sprachdateien für {string.Join(", ", missingLanguages)}.",
                           $"[ERROR] The offline files lack the languages {string.Join(", ", missingLanguages)}."));
                    if (window is not null)
                        await MessageBox.ShowInfo(window, Tr("Sprachen fehlen offline", "Languages missing offline"), message);
                    return;
                }
                mode = InstallMode.Online;
            }

            // --- Offline gewuenscht, aber nichts da ---
            if (mode == InstallMode.Offline && !entry.Entry.Offline.Available)
            {
                var message = Tr(
                    $"Für {entry.Entry.ChannelFolderName} liegen keine Offline-Dateien vor.\n\n" +
                    "Entweder den Modus auf \"Online\" oder \"Automatisch\" stellen, oder die Dateien " +
                    "vorher mit \"Offline laden\" beim Eintrag herunterladen.",
                    $"There are no offline files for {entry.Entry.ChannelFolderName}.\n\n" +
                    "Either switch the mode to \"Online\" or \"Automatic\", or first download the files " +
                    "with \"Download offline\" on the entry.");
                Log(Tr("[FEHLER] Keine Offline-Dateien vorhanden.", "[ERROR] No offline files present."));
                if (window is not null)
                    await MessageBox.ShowInfo(window, Tr("Keine Offline-Dateien", "No offline files"), message);
                return;
            }

            // --- Warnung: Offline-Stand ist aelter als online ---
            if (mode == InstallMode.Offline && entry.IsOutdated && window is not null)
            {
                var question = Tr(
                    $"Die Offline-Dateien haben Version {entry.Entry.Offline.LatestVersion},\n" +
                    $"online wird bereits {entry.OnlineVersion} angeboten.\n\n" +
                    "Trotzdem mit den älteren Offline-Dateien installieren?\n" +
                    "(Nein bricht ab - dann kann im Modus \"Online\" installiert werden.)",
                    $"The offline files are version {entry.Entry.Offline.LatestVersion},\n" +
                    $"while {entry.OnlineVersion} is already offered online.\n\n" +
                    "Install from the older offline files anyway?\n" +
                    "(No cancels - you can then install using the \"Online\" mode.)");

                var proceed = await MessageBox.ShowYesNo(window,
                    Tr("Offline-Dateien sind veraltet", "Offline files are outdated"), question);

                if (!proceed)
                {
                    Log(Tr("Abgebrochen - Offline-Dateien sind veraltet.",
                           "Cancelled - offline files are outdated."));
                    return;
                }
            }

            // Einmal gelesen: Der Schalter gilt fuer den ganzen Durchlauf, auch
            // wenn er waehrenddessen umgelegt wuerde.
            var automatic = RemoveIncompatibleOffice;

            // --- Vorhandenes Office, das sich nicht vertraegt ---
            var conflicts = await FindOfficeConflictsAsync(entry.Entry);
            var removeConflicts = false;

            if (conflicts.Any)
            {
                Log(Tr("Nicht kompatibles Office gefunden:", "Incompatible Office found:"));
                foreach (var line in conflicts.Lines) Log("  " + line);

                if (automatic)
                {
                    removeConflicts = true;
                    Log(Tr("Automatisch entfernen ist eingeschaltet - wird vor der Installation entfernt.",
                           "Automatic removal is on - will be removed before installing."));
                }
                else if (window is not null)
                {
                    var choice = await MessageBox.ShowChoice(window,
                        Tr("Nicht kompatibles Office gefunden", "Incompatible Office found"),
                        Tr($"Auf diesem Computer ist Office installiert, das sich nicht mit\n" +
                           $"{entry.Title} ({entry.Entry.ClientEdition} Bit · {entry.Entry.ChannelFolderName}) verträgt:\n\n" +
                           string.Join("\n", conflicts.Lines) + "\n\n" +
                           "Soll es vor der Installation entfernt werden?\n" +
                           "Bleibt es, bricht das Deployment Tool die Installation voraussichtlich ab.",
                           $"Office is installed on this computer that is incompatible with\n" +
                           $"{entry.Title} ({entry.Entry.ClientEdition}-bit · {entry.Entry.ChannelFolderName}):\n\n" +
                           string.Join("\n", conflicts.Lines) + "\n\n" +
                           "Remove it before installing?\n" +
                           "If it stays, the deployment tool will most likely abort the installation."),
                        new MessageBox.Choice(Tr("Abbrechen", "Cancel")),
                        new MessageBox.Choice(Tr("Behalten", "Keep")),
                        new MessageBox.Choice(Tr("Entfernen", "Remove"), Danger: true));

                    if (choice == 2)
                    {
                        removeConflicts = true;
                        Log(Tr("Wird vor der Installation entfernt.", "Will be removed before installing."));
                    }
                    else if (choice == 1)
                    {
                        Log(Tr("Wird behalten - auch RemoveMSI entfällt für diese Installation.",
                               "Kept - RemoveMSI is dropped for this installation as well."));
                    }
                    else
                    {
                        Log(Tr("Abgebrochen.", "Cancelled."));
                        return;
                    }
                }
            }

            // MSI-Office entfernt das Deployment Tool beim Installieren selbst -
            // ueber RemoveMSI in der Kopie der Konfiguration. Ohne Fund bleibt
            // die Vorlage unangetastet (null), sonst entscheidet die Antwort.
            bool? removeMsi = conflicts.HasMsi ? removeConflicts : null;

            // --- Vorbereiten ---
            InstallPlan plan;
            try
            {
                plan = await Task.Run(() => InstallRunner.Prepare(entry.Entry, SelectedMode, removeMsi: removeMsi,
                                                                  customization: customization));
            }
            catch (Exception ex)
            {
                Log(Tr($"[FEHLER] Vorbereitung fehlgeschlagen: {ex.Message}",
                       $"[ERROR] Preparation failed: {ex.Message}"));
                if (window is not null)
                    await MessageBox.ShowInfo(window, Tr("Vorbereitung fehlgeschlagen", "Preparation failed"), ex.Message);
                return;
            }

            var source = plan.EffectiveMode == InstallMode.Offline
                ? Tr($"Offline aus {plan.SourcePath}", $"offline from {plan.SourcePath}")
                : Tr("Online vom Microsoft-CDN", "online from the Microsoft CDN");

            Log(Tr($"Modus: {source}", $"Mode: {source}"));
            LogCustomization(plan.Customization);

            if (plan.LanguagesMissingOffline.Count > 0)
                Log(Tr($"[!] Im Offline-Bestand fehlen die Sprachdateien für " +
                       $"{string.Join(", ", plan.LanguagesMissingOffline)} - deshalb online. " +
                       "\"Offline erneuern\" lädt sie in den Bestand nach.",
                       $"[!] The offline files lack the language files for " +
                       $"{string.Join(", ", plan.LanguagesMissingOffline)} - installing online instead. " +
                       "\"Refresh offline\" adds them to the offline files."));

            // Ein Kanal, der nicht zum Ordner passt, ist der haeufigste Grund
            // fuer "This product can't be installed on the selected update
            // channel". Deshalb steht der Fund direkt vor dem Start im
            // Protokoll - nicht nur beim Durchsuchen.
            if (plan.ChannelCorrectedFrom is not null)
                Log(Tr($"[!] In der Vorlage steht Channel=\"{plan.ChannelCorrectedFrom}\", der Ordner ist " +
                       $"{plan.Channel}. Verwendet wird {plan.Channel} - bitte die XML-Datei berichtigen.",
                       $"[!] The template says Channel=\"{plan.ChannelCorrectedFrom}\" but the folder is " +
                       $"{plan.Channel}. Using {plan.Channel} - please correct the XML file."));

            // Ohne festgeschriebene Version wuerde das Deployment Tool den
            // aktuellen Build beim CDN erfragen und ihn herunterladen.
            if (plan.PinnedVersion is not null)
                Log(Tr($"Version festgeschrieben: {plan.PinnedVersion} - es wird nichts aus dem Internet geladen.",
                       $"Version pinned: {plan.PinnedVersion} - nothing will be downloaded from the internet."));
            Log(Tr($"Konfiguration: {plan.ConfigurationFile}", $"Configuration: {plan.ConfigurationFile}"));
            Log(Tr($"Aufruf: {plan.CommandLine}", $"Command: {plan.CommandLine}"));

            // Keine Rueckfrage vor dem Start: Der Klick auf "Installieren" ist
            // die Bestaetigung. Gefragt wird nur noch zu nicht kompatiblem
            // Office, und das nur bei ausgeschaltetem Schalter (siehe oben).

            // --- Nicht kompatibles Click-to-Run vorher entfernen ---
            // MSI braucht hier nichts: Das erledigt RemoveMSI beim Installieren.
            if (removeConflicts && conflicts.HasClickToRun && !await RemoveClickToRunAsync(entry.Entry, window))
                return;

            // --- Starten und warten ---
            IsBusy = true;
            BusyText = Tr($"{entry.Title} wird installiert - der Fortschritt erscheint im Fenster von Microsoft.",
                          $"Installing {entry.Title} - progress is shown in the Microsoft window.");

            using var process = await StartSetupAsync(plan, window);
            if (process is null) return;

            Log(Tr($"Gestartet (PID {process.Id}). Warte auf das Ende der Installation...",
                   $"Started (PID {process.Id}). Waiting for the installation to finish..."));

            await process.WaitForExitAsync();

            var code = process.ExitCode;

            // Rueckgabewert 0 allein genuegt nicht - siehe InstalledOffice.VerifyInstalled.
            var nichtBestaetigt = code == 0
                ? await Task.Run(() => InstalledOffice.VerifyInstalled(entry.Entry.Configuration.ProductId))
                : null;

            if (code == 0 && nichtBestaetigt is null)
            {
                Log(Tr("Fertig! Die Installation wurde ohne Fehler beendet.",
                       "Done! The installation finished without errors."));
                closeWhenDone = CloseAfterInstall;
            }
            else if (code == 0)
            {
                Log(Tr($"[!] Das Deployment Tool meldete Erfolg, aber: {nichtBestaetigt}",
                       $"[!] The deployment tool reported success, but: {nichtBestaetigt}"));
                if (window is not null)
                    await MessageBox.ShowInfo(window,
                        Tr("Installation nicht bestätigt", "Installation not confirmed"),
                        Tr($"Das Deployment Tool hat sich ohne Fehler beendet, aber:\n\n{nichtBestaetigt}\n\n" +
                           "Wurde die Installation im Fenster von Microsoft abgebrochen oder dort ein Fehler " +
                           "angezeigt? Dann bitte noch einmal versuchen. Einzelheiten stehen in den " +
                           "Protokolldateien unter %TEMP%.",
                           $"The deployment tool finished without error, but:\n\n{nichtBestaetigt}\n\n" +
                           "Was the installation cancelled in the Microsoft window, or did it show an error? " +
                           "Then please try again. Details are in the log files under %TEMP%."));
            }
            else
            {
                Log(Tr($"[FEHLER] Das Deployment Tool endete mit Rückgabewert {code}.",
                       $"[ERROR] The deployment tool exited with code {code}."));
                if (window is not null)
                    await MessageBox.ShowInfo(window,
                        Tr("Installation fehlgeschlagen", "Installation failed"),
                        Tr($"Das Office Deployment Tool endete mit Rückgabewert {code}.\n\n" +
                           "Einzelheiten stehen in den Protokolldateien unter %TEMP%.",
                           $"The Office Deployment Tool exited with code {code}.\n\n" +
                           "Details are in the log files under %TEMP%."));
            }
        }
        catch (Exception ex)
        {
            ActivityLog.Error("InstallEntryAsync", ex);
            Log(Tr($"[FEHLER] {ex.Message}", $"[ERROR] {ex.Message}"));
        }
        finally
        {
            CleanTemp();
            IsBusy = false;
            BusyText = "";
            UiEnabled = true;
        }

        if (closeWhenDone) Exit();
    }

    /// <summary>
    /// Sucht installiertes Office, das der Installation im Weg steht.
    ///
    /// Laesst sich die Registry nicht lesen, geht es weiter wie bisher: Die
    /// Suche ist eine Hilfe, keine Voraussetzung - sie darf keine Installation
    /// verhindern, die vorher funktioniert haette.
    /// </summary>
    private async Task<OfficeConflictReport> FindOfficeConflictsAsync(CatalogEntry entry)
    {
        try
        {
            var inventory = await Task.Run(InstalledOffice.Scan);
            return InstalledOffice.FindConflicts(inventory, entry.ClientEdition,
                                                 entry.Channel?.FolderName ?? entry.ChannelFolderName);
        }
        catch (Exception ex)
        {
            ActivityLog.Error("FindOfficeConflicts", ex);
            Log(Tr($"[!] Installiertes Office ließ sich nicht prüfen: {ex.Message}",
                   $"[!] Installed Office could not be checked: {ex.Message}"));
            return OfficeConflictReport.None;
        }
    }

    /// <summary>
    /// Entfernt alle Click-to-Run-Produkte und wartet auf das Ende.
    ///
    /// Gibt false zurueck, wenn das Entfernen gescheitert ist. Dann wird gar
    /// nicht erst installiert - das Deployment Tool scheiterte sonst an genau
    /// dem Office, das gerade nicht wegging.
    /// </summary>
    private async Task<bool> RemoveClickToRunAsync(CatalogEntry entry, Window? window)
    {
        IsBusy = true;
        BusyText = Tr("Nicht kompatibles Office wird entfernt - der Fortschritt erscheint im Fenster von Microsoft.",
                      "Removing incompatible Office - progress is shown in the Microsoft window.");

        var plan = await Task.Run(() => InstallRunner.PrepareClickToRunRemoval(entry));
        Log(Tr("Entferne Click-to-Run ...", "Removing Click-to-Run ..."));
        Log(Tr($"Aufruf: {plan.CommandLine}", $"Command: {plan.CommandLine}"));

        using var process = await StartSetupAsync(plan, window);
        if (process is null) return false;

        await process.WaitForExitAsync();

        // Auch hier zaehlt nicht nur der Rueckgabewert: Ist das alte Office
        // noch eingetragen, scheiterte die Installation danach genau daran.
        var rest = process.ExitCode == 0 ? await Task.Run(InstalledOffice.VerifyClickToRunRemoved) : null;

        if (process.ExitCode == 0 && rest is null)
        {
            Log(Tr("Click-to-Run entfernt.", "Click-to-Run removed."));
            return true;
        }

        var grund = rest ?? Tr($"Rückgabewert {process.ExitCode}", $"exit code {process.ExitCode}");
        Log(Tr($"[FEHLER] Das Entfernen ist nicht gelungen ({grund}) - es wird nicht installiert.",
               $"[ERROR] Removal did not succeed ({grund}) - nothing will be installed."));
        if (window is not null)
            await MessageBox.ShowInfo(window,
                Tr("Entfernen fehlgeschlagen", "Removal failed"),
                Tr($"Das vorhandene Office ließ sich nicht entfernen:\n{grund}\n\n" +
                   "Die Installation wurde deshalb nicht gestartet. Einzelheiten stehen in den " +
                   "Protokolldateien unter %TEMP%.",
                   $"The existing Office could not be removed:\n{grund}\n\n" +
                   "The installation was therefore not started. Details are in the log files under %TEMP%."));
        return false;
    }

    // ------------------------------------------------------------ Offline-Bestand

    /// <summary>
    /// Laedt die Offline-Quelldateien einer Installationsbasis herunter
    /// beziehungsweise zieht einen vorhandenen Bestand auf den neuesten Stand.
    /// Das Deployment Tool holt dabei nur, was fehlt.
    /// </summary>
    private async Task DownloadOfflineAsync(OfficeEntryViewModel entry)
    {
        if (!UiEnabled) return;
        var window = ActiveWindow;

        try
        {
            UiEnabled = false;
            Log("");
            Log("=========================================");

            if (!entry.Entry.CanInstall)
            {
                var reason = entry.Entry.SetupExecutable is null
                    ? Tr("Es wurde keine setup.exe gefunden.", "No setup.exe was found.")
                    : Tr("Die Konfigurationsdatei ist nicht auswertbar.", "The configuration file cannot be read.");
                Log("[FEHLER] " + reason);
                if (window is not null)
                    await MessageBox.ShowInfo(window, Tr("Nicht möglich", "Not possible"), reason);
                return;
            }

            var vorhanden = entry.Entry.Offline.Available;
            var titel = vorhanden
                ? Tr("Offline-Dateien aktualisieren", "Update offline files")
                : Tr("Offline-Dateien herunterladen", "Download offline files");

            var bestand = vorhanden
                ? Tr($"Vorhanden: Version {entry.Entry.Offline.LatestVersion} " +
                     $"({OfflineSource.FormatBytes(entry.Entry.Offline.SizeInBytes)})",
                     $"Present: version {entry.Entry.Offline.LatestVersion} " +
                     $"({OfflineSource.FormatBytes(entry.Entry.Offline.SizeInBytes)})")
                : Tr("Bisher liegen keine Offline-Dateien vor.", "No offline files present so far.");

            var ziel = entry.OnlineVersion is null
                ? Tr("Es wird der aktuell angebotene Stand geladen.", "The currently offered build will be downloaded.")
                : Tr($"Geladen wird Version {entry.OnlineVersion}.", $"Version {entry.OnlineVersion} will be downloaded.");

            // Gewaehlte Sprachen und Korrekturhilfen kommen mit in den Bestand.
            var languages = BuildDownloadLanguages();
            ziel += LanguagesForDownloadText(languages);

            if (window is not null)
            {
                var confirm = await MessageBox.ShowYesNo(window, titel,
                    Tr($"{entry.Title}\n{entry.Entry.ClientEdition} Bit · {entry.Entry.ChannelFolderName}\n\n" +
                       $"{bestand}\n{ziel}\n\n" +
                       $"Zielordner:\n{entry.Entry.Configuration.BaseFolder}\n\n" +
                       "Ein vollständiger Bestand ist mehrere Gigabyte groß; vorhandene Dateien werden " +
                       "nicht erneut geladen. Der Vorgang läuft ohne eigenes Fenster und kann dauern.\n\n" +
                       "Jetzt starten?",
                       $"{entry.Title}\n{entry.Entry.ClientEdition}-bit · {entry.Entry.ChannelFolderName}\n\n" +
                       $"{bestand}\n{ziel}\n\n" +
                       $"Target folder:\n{entry.Entry.Configuration.BaseFolder}\n\n" +
                       "A full set is several gigabytes; existing files are not downloaded again. " +
                       "The process runs without a window of its own and may take a while.\n\n" +
                       "Start now?"));

                if (!confirm)
                {
                    Log(Tr("Abgebrochen.", "Cancelled."));
                    return;
                }
            }

            var plan = await Task.Run(() => InstallRunner.PrepareDownload(entry.Entry, languages: languages));
            Log(Tr($"Lade Offline-Dateien nach {plan.SourcePath}", $"Downloading offline files to {plan.SourcePath}"));
            LogCustomization(plan.Customization, includeApps: false);
            Log(Tr($"Aufruf: {plan.CommandLine}", $"Command: {plan.CommandLine}"));

            IsBusy = true;
            BusyText = Tr($"Offline-Dateien für {entry.Entry.ChannelFolderName} werden geladen - das kann dauern.",
                          $"Downloading offline files for {entry.Entry.ChannelFolderName} - this may take a while.");

            var beobachtung = await PlanProgress(plan.SourcePath, entry.OnlineVersion);

            using var process = await StartDownloadAsync(plan, entry.Entry.Configuration.BaseFolder, window);
            if (process is null) return;

            Log(Tr($"Gestartet (PID {process.Id}).", $"Started (PID {process.Id})."));
            await WaitWithProgress(process, beobachtung);

            // Rueckgabewert 0 heisst nicht zwingend, dass auch etwas ankam -
            // deshalb wird der Bestand nachgeprueft, bevor aufgeraeumt wird.
            var unvollstaendig = process.ExitCode == 0
                ? OfflineSource.VerifyDownload(entry.Entry.Configuration.BaseFolder,
                                               entry.Entry.ClientEdition, entry.OnlineVersion, languages)
                : null;

            if (process.ExitCode == 0 && unvollstaendig is null)
            {
                OfflineSource.CompleteDownload(entry.Entry.Configuration.BaseFolder);
                Log(Tr("Fertig! Die Offline-Dateien wurden geladen.", "Done! The offline files were downloaded."));

                if (CleanupAfterUpdate)
                    AufraeumenNachDownload(entry.Entry.Configuration.BaseFolder);

                UiEnabled = true;
                OnlineVersionService.ClearCache();
                await Scan();   // damit die neue Version sofort in der Liste steht
                return;
            }

            if (unvollstaendig is not null)
            {
                Log(Tr($"[FEHLER] Das Deployment Tool meldete Erfolg, der Bestand ist aber unvollständig: {unvollstaendig}",
                       $"[ERROR] The deployment tool reported success, but the files are incomplete: {unvollstaendig}"));
                if (window is not null)
                    await MessageBox.ShowInfo(window,
                        Tr("Download unvollständig", "Download incomplete"),
                        Tr($"Das Deployment Tool hat sich ohne Fehler beendet, aber es fehlt etwas:\n\n{unvollstaendig}\n\n" +
                           "Alte Stände wurden deshalb nicht entfernt. Häufige Ursachen: eine unterbrochene " +
                           "Internetverbindung oder ein Proxy, der den Download verhindert. Einfach noch einmal versuchen - " +
                           "vorhandene Dateien werden nicht erneut geladen.",
                           $"The deployment tool finished without error, but something is missing:\n\n{unvollstaendig}\n\n" +
                           "Old builds were therefore not removed. Common causes: an interrupted internet " +
                           "connection or a proxy blocking the download. Simply try again - existing files are " +
                           "not downloaded again."));

                // Die Liste zeigt sonst weiter den Stand von vor dem Versuch.
                UiEnabled = true;
                await Scan();
                return;
            }

            Log(Tr($"[FEHLER] Das Deployment Tool endete mit Rückgabewert {process.ExitCode}.",
                   $"[ERROR] The deployment tool exited with code {process.ExitCode}."));
            if (window is not null)
                await MessageBox.ShowInfo(window,
                    Tr("Download fehlgeschlagen", "Download failed"),
                    Tr($"Das Office Deployment Tool endete mit Rückgabewert {process.ExitCode}.\n\n" +
                       "Häufige Ursachen: kein Schreibrecht im Zielordner, zu wenig Plattenplatz " +
                       "oder eine unterbrochene Internetverbindung.",
                       $"The Office Deployment Tool exited with code {process.ExitCode}.\n\n" +
                       "Common causes: no write permission in the target folder, not enough disk space " +
                       "or an interrupted internet connection."));

            UiEnabled = true;
            await Scan();
        }
        catch (Exception ex)
        {
            ActivityLog.Error("DownloadOfflineAsync", ex);
            Log(Tr($"[FEHLER] {ex.Message}", $"[ERROR] {ex.Message}"));
        }
        finally
        {
            CleanTemp();
            IsBusy = false;
            BusyText = "";
            UiEnabled = true;
        }
    }

    // ------------------------------------------------------------ Alles aktualisieren

    [ObservableProperty] private bool _isBatchRunning;

    /// <summary>Nach erfolgreichem Download den alten Stand entfernen.</summary>
    [ObservableProperty] private bool _cleanupAfterUpdate = true;

    private CancellationTokenSource? _batchCts;

    [RelayCommand]
    private void CancelBatch()
    {
        _batchCts?.Cancel();
        Log(Tr("Abbruch angefordert - der gerade laufende Download wird noch zu Ende geführt.",
               "Cancellation requested - the download currently running will still finish."));
    }

    /// <summary>"1 Installationsbasis" / "3 Installationsbasen" - je nach Sprache.</summary>
    private static string Basen(int anzahl)
        => anzahl == 1
            ? Tr("1 Installationsbasis", "1 installation base")
            : Tr($"{anzahl} Installationsbasen", $"{anzahl} installation bases");

    /// <summary>"1 Produkt" / "4 Produkte" - je nach Sprache.</summary>
    private static string Produkte(int anzahl)
        => anzahl == 1 ? Tr("1 Produkt", "1 product") : Tr($"{anzahl} Produkte", $"{anzahl} products");

    /// <summary>
    /// Bringt saemtliche Installationsbasen auf den aktuellen Stand - beide
    /// Architekturen. Basen mit vorhandenen Dateien werden nachgezogen, leere
    /// Basen komplett geladen.
    ///
    /// Je Basis laeuft genau EIN Aufruf des Deployment Tools mit allen Produkten
    /// dieser Basis in einer gemeinsamen Konfiguration. Frueher war es ein
    /// Aufruf je Konfigurationsdatei - bei acht Dateien in "Current" also
    /// achtmal derselbe Vorgang.
    /// </summary>
    [RelayCommand]
    private async Task UpdateAllOffline()
    {
        if (!UiEnabled) return;
        var window = ActiveWindow;

        // Je Installationsbasis eine Gruppe (Architektur + Basis).
        var groups = _catalog.Entries
            .Where(e => e.CanInstall)
            .GroupBy(e => $"{e.Configuration.ArchitectureFolderName}\\{e.ChannelFolderName}")
            .OrderBy(g => g.First().Configuration.ArchitectureFolderName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(g => g.First().Channel?.SortOrder ?? 99)
            .Select(g => new
            {
                Name = g.Key,
                Entries = g.ToList(),
                HasOffline = g.First().Offline.Available,
                Local = g.First().Offline.LatestVersion,
                Online = g.First().Channel is not null
                         && _onlineVersions.TryGetValue(g.First().Channel!.FolderName, out var v) ? v : null
            })
            .ToList();

        if (groups.Count == 0)
        {
            Log(Tr("Nichts zu tun - es wurde keine brauchbare Konfiguration gefunden.",
                   "Nothing to do - no usable configuration was found."));
            if (window is not null)
                await MessageBox.ShowInfo(window, Tr("Nichts zu tun", "Nothing to do"),
                    Tr("Im Paketordner wurde keine brauchbare Konfiguration gefunden. " +
                       "Fehlt vielleicht die setup.exe?",
                       "No usable configuration was found in the package folder. " +
                       "Is setup.exe perhaps missing?"));
            return;
        }

        var zuAktualisieren = groups.Where(g => g.HasOffline).ToList();
        var neuZuLaden = groups.Where(g => !g.HasOffline).ToList();

        // Gewaehlte Sprachen und Korrekturhilfen kommen mit in den Bestand.
        var languages = BuildDownloadLanguages();
        var veraltet = zuAktualisieren.Count(g => g.Online is not null && g.Local is not null && g.Online > g.Local);

        if (window is not null)
        {
            var uebersicht = string.Join("\n", groups.Select(g =>
            {
                var zustand = !g.HasOffline
                    ? Tr("wird komplett geladen", "will be downloaded in full")
                    : g.Online is null
                        ? Tr("Stand online unbekannt, wird abgeglichen", "online build unknown, will be checked")
                        : g.Local is not null && g.Online > g.Local
                            ? $"{g.Local} -> {g.Online}"
                            : Tr("aktuell, wird nur geprüft", "up to date, will only be verified");
                return $"  {g.Name}  ({Produkte(g.Entries.Count)}, {zustand})";
            }));

            var warnung = neuZuLaden.Count > 0
                ? Tr(neuZuLaden.Count == 1
                         ? "\nACHTUNG: Eine Basis hat noch gar keine Dateien - dort werden mehrere Gigabyte geladen.\n"
                         : $"\nACHTUNG: {neuZuLaden.Count} Basen haben noch gar keine Dateien - " +
                           "dort werden mehrere Gigabyte geladen.\n",
                     neuZuLaden.Count == 1
                         ? "\nWARNING: One base has no files at all - several gigabytes will be downloaded there.\n"
                         : $"\nWARNING: {neuZuLaden.Count} bases have no files at all - " +
                           "several gigabytes will be downloaded there.\n")
                : "";

            var aufraeumen = CleanupAfterUpdate
                ? Tr("\nAlte Stände werden nach dem Download entfernt.",
                     "\nOld builds will be removed after the download.")
                : Tr("\nAlte Stände bleiben erhalten.", "\nOld builds will be kept.");

            var confirm = await MessageBox.ShowYesNo(window,
                Tr("Alle Offline-Bestände aktualisieren oder herunterladen",
                   "Update or download all offline sets"),
                Tr($"{Basen(groups.Count)}, je ein Durchlauf:\n\n{uebersicht}\n" +
                   (veraltet == 1 ? "\nBei einer Basis ist online ein neuerer Stand bekannt.\n"
                    : veraltet > 1 ? $"\nBei {veraltet} Basen ist online ein neuerer Stand bekannt.\n" : "") +
                   warnung + aufraeumen + LanguagesForDownloadText(languages) +
                   "\n\nEs wird nur geladen, was fehlt. Abbrechen ist jederzeit möglich.\n\nJetzt starten?",
                   $"{Basen(groups.Count)}, one run each:\n\n{uebersicht}\n" +
                   (veraltet == 1 ? "\nA newer build is known online for one base.\n"
                    : veraltet > 1 ? $"\nA newer build is known online for {veraltet} bases.\n" : "") +
                   warnung + aufraeumen + LanguagesForDownloadText(languages) +
                   "\n\nOnly missing files are downloaded. You can cancel at any point.\n\nStart now?"));

            if (!confirm)
            {
                Log(Tr("Abgebrochen.", "Cancelled."));
                return;
            }
        }

        var cts = new CancellationTokenSource();
        _batchCts = cts;

        var erfolg = 0;
        var fehler = 0;
        var abgebrochen = false;
        long freigegeben = 0;

        try
        {
            UiEnabled = false;
            IsBatchRunning = true;
            IsBusy = true;

            Log("");
            Log("=========================================");
            Log(Tr($"Bearbeite {Basen(groups.Count)} ({zuAktualisieren.Count} aktualisieren, " +
                   $"{neuZuLaden.Count} neu laden)...",
                   $"Processing {Basen(groups.Count)} ({zuAktualisieren.Count} to update, " +
                   $"{neuZuLaden.Count} to download)..."));

            for (var index = 0; index < groups.Count; index++)
            {
                if (cts.IsCancellationRequested) { abgebrochen = true; break; }

                var group = groups[index];
                BusyText = Tr($"{index + 1} von {groups.Count}: {group.Name}",
                              $"{index + 1} of {groups.Count}: {group.Name}");
                Log($"[{index + 1}/{groups.Count}] {group.Name} - {Produkte(group.Entries.Count)}");

                try
                {
                    var plan = await Task.Run(() => InstallRunner.PrepareBaseDownload(group.Entries, languages: languages),
                                              cts.Token);

                    var beobachtung = await PlanProgress(plan.SourcePath, group.Online);
                    using var process = await StartDownloadAsync(
                        plan, group.Entries[0].Configuration.BaseFolder, window);
                    if (process is null)
                    {
                        // Nicht vertrauenswuerdige setup.exe und "Abbrechen":
                        // Das gilt dann fuer den ganzen Lauf.
                        fehler++;
                        abgebrochen = true;
                        break;
                    }

                    await WaitWithProgress(process, beobachtung);

                    if (process.ExitCode != 0)
                    {
                        fehler++;
                        Log(Tr($"      [FEHLER] Rückgabewert {process.ExitCode}.",
                               $"      [ERROR] exit code {process.ExitCode}."));
                        continue;
                    }

                    var basis = group.Entries[0];
                    var unvollstaendig = OfflineSource.VerifyDownload(
                        basis.Configuration.BaseFolder, basis.ClientEdition, group.Online, languages);
                    if (unvollstaendig is not null)
                    {
                        fehler++;
                        Log(Tr($"      [FEHLER] Unvollständig: {unvollstaendig}",
                               $"      [ERROR] Incomplete: {unvollstaendig}"));
                        continue;
                    }

                    OfflineSource.CompleteDownload(basis.Configuration.BaseFolder);
                    erfolg++;
                    Log(Tr("      fertig.", "      done."));

                    if (CleanupAfterUpdate)
                        freigegeben += AufraeumenNachDownload(group.Entries[0].Configuration.BaseFolder);
                }
                catch (Exception ex)
                {
                    fehler++;
                    Log(Tr($"      [FEHLER] {ex.Message}", $"      [ERROR] {ex.Message}"));
                }
            }

            Log("");
            Log(Tr($"Ergebnis: {erfolg} erfolgreich, {fehler} fehlgeschlagen" +
                   (abgebrochen ? ", vorzeitig abgebrochen." : ".") +
                   (freigegeben > 0 ? $" {OfflineSource.FormatBytes(freigegeben)} durch Aufräumen freigegeben." : ""),
                   $"Result: {erfolg} succeeded, {fehler} failed" +
                   (abgebrochen ? ", cancelled early." : ".") +
                   (freigegeben > 0 ? $" {OfflineSource.FormatBytes(freigegeben)} freed by cleanup." : "")));
        }
        catch (Exception ex)
        {
            ActivityLog.Error("UpdateAllOffline", ex);
            Log(Tr($"[FEHLER] {ex.Message}", $"[ERROR] {ex.Message}"));
        }
        finally
        {
            CleanTemp();
            _batchCts = null;
            IsBatchRunning = false;
            IsBusy = false;
            BusyText = "";
            UiEnabled = true;
        }

        // Auch dieser Nachlauf lag frueher ungeschuetzt hinter dem finally.
        try
        {
            OnlineVersionService.ClearCache();
            await Scan();
        }
        catch (OperationCanceledException) { /* abgeloest - kein Fehler */ }
        catch (Exception ex)
        {
            ActivityLog.Error("UpdateAllOffline/Scan", ex);
            Log(Tr($"[FEHLER] {ex.Message}", $"[ERROR] {ex.Message}"));
        }

        if (ActiveWindow is { } fenster)
        {
            await MessageBox.ShowInfo(fenster,
                Tr("Abgeschlossen", "Finished"),
                Tr($"{Basen(groups.Count)}: {erfolg} erfolgreich, {fehler} fehlgeschlagen" +
                   (groups.Count - erfolg - fehler > 0 ? $", {groups.Count - erfolg - fehler} nicht mehr begonnen." : ".") +
                   (fehler > 0 ? "\nEinzelheiten zu den Fehlern stehen im Protokoll." : "") +
                   (freigegeben > 0 ? $"\nDurch das Entfernen alter Stände wurden {OfflineSource.FormatBytes(freigegeben)} frei." : "") +
                   (abgebrochen ? "\nDer Vorgang wurde vorzeitig abgebrochen." : ""),
                   $"{Basen(groups.Count)}: {erfolg} succeeded, {fehler} failed" +
                   (groups.Count - erfolg - fehler > 0 ? $", {groups.Count - erfolg - fehler} not started." : ".") +
                   (fehler > 0 ? "\nSee the log for details on the failures." : "") +
                   (freigegeben > 0 ? $"\nRemoving old builds freed {OfflineSource.FormatBytes(freigegeben)}." : "") +
                   (abgebrochen ? "\nThe process was cancelled early." : "")));
        }
    }

    /// <summary>
    /// Entfernt nach einem Download die aelteren Staende aus dem Ordner und
    /// gibt zurueck, wie viel dadurch frei wurde. Behalten wird immer der
    /// neueste vorhandene Stand.
    /// </summary>
    private long AufraeumenNachDownload(string baseFolder)
    {
        try
        {
            // Frisch einlesen - der Download hat den Ordner gerade veraendert.
            var aktuell = OfflineSource.Detect(baseFolder, 64);
            if (aktuell.LatestVersion is null) return 0;

            var ergebnis = OfflineSource.CleanupOldVersions(baseFolder, aktuell.LatestVersion);

            if (ergebnis.AnythingRemoved)
            {
                Log(Tr($"      Alten Stand entfernt: {ergebnis.Describe()} " +
                       $"({OfflineSource.FormatBytes(ergebnis.FreedBytes)} frei)",
                       $"      Removed old build: {ergebnis.Describe()} " +
                       $"({OfflineSource.FormatBytes(ergebnis.FreedBytes)} freed)"));
            }

            foreach (var problem in ergebnis.Problems)
                Log(Tr($"      [!] Aufräumen: {problem}", $"      [!] Cleanup: {problem}"));

            return ergebnis.FreedBytes;
        }
        catch (Exception ex)
        {
            Log(Tr($"      [!] Aufräumen fehlgeschlagen: {ex.Message}",
                   $"      [!] Cleanup failed: {ex.Message}"));
            return 0;
        }
    }

    // ------------------------------------------------------------ Deployment Tool

    /// <summary>
    /// Prueft die Fassung des Deployment Tools und ersetzt sie durch die
    /// aktuelle vom Microsoft Download Center.
    ///
    /// Ohne Rueckfrage und ohne Erfolgsmeldung: Der Klick auf den Knopf ist
    /// die Zustimmung, und was geschehen ist, steht im Protokoll. Ein Fenster
    /// erscheint nur noch, wenn etwas schiefgeht.
    /// </summary>
    [RelayCommand]
    private async Task UpdateDeploymentTool()
    {
        if (!UiEnabled && !_batchSetup) return;
        var window = ActiveWindow;

        try
        {
            UiEnabled = false;
            IsBusy = true;
            BusyText = Tr("Suche nach dem Office Deployment Tool...", "Looking for the Office Deployment Tool...");
            Log("");
            Log("=========================================");
            if (!await ConnectivityService.IsOnlineAsync())
            {
                IsOffline = true;
                Log(Tr("Der Rechner ist offline - es kann nichts geladen werden.",
                       "The computer is offline - nothing can be downloaded."));
                if (window is not null)
                    await MessageBox.ShowInfo(window,
                        Tr("Keine Internetverbindung", "No internet connection"),
                        Tr("Der Rechner ist derzeit offline. Das Deployment Tool lässt sich erst holen, " +
                           "wenn wieder eine Verbindung besteht.",
                           "The computer is currently offline. The deployment tool can only be fetched " +
                           "once a connection is available again."));
                return;
            }

            IsOffline = false;
            Log(Tr("Frage beim Microsoft Download Center nach dem Deployment Tool...",
                   "Asking the Microsoft Download Center about the deployment tool..."));

            var release = await DeploymentToolService.ResolveLatestAsync(RootFolder);
            OdtOnlineVersion = release?.Version;

            if (release is null)
            {
                Log(Tr("[FEHLER] Der Downloadlink ließ sich nicht ermitteln.",
                       "[ERROR] The download link could not be determined."));

                if (window is not null)
                {
                    var open = await MessageBox.ShowYesNo(window,
                        Tr("Kein Downloadlink gefunden", "No download link found"),
                        Tr("Die Downloadseite von Microsoft war nicht erreichbar oder ihr Aufbau hat sich geändert.\n\n" +
                           "Soll die Seite jetzt im Browser geöffnet werden?\n\n" +
                           "Die heruntergeladene Datei einfach mit\n" +
                           "officedeploymenttool.exe /quiet /extract:<Ordner>\n" +
                           "entpacken und die setup.exe ins Paket legen.\n\n" +
                           "Dauerhaft lässt sich die Adresse in Versionscheck\\ODT-Url.txt hinterlegen.",
                           "The Microsoft download page was unreachable or its layout has changed.\n\n" +
                           "Open the page in the browser now?\n\n" +
                           "Extract the downloaded file using\n" +
                           "officedeploymenttool.exe /quiet /extract:<folder>\n" +
                           "and place setup.exe in the package.\n\n" +
                           "A fixed address can be stored in Versionscheck\\ODT-Url.txt."));

                    if (open) DeploymentToolService.OpenDownloadPage();
                }
                return;
            }

            Log(Tr($"Angeboten wird {release.Version} ({release.FileName}).",
                   $"Version {release.Version} is offered ({release.FileName})."));

            if (!DeploymentToolService.NeedsUpdate(OdtLocalVersion, release.Version))
            {
                Log(Tr($"Das vorhandene Deployment Tool {OdtLocalVersion} ist aktuell - nichts zu tun.",
                       $"The installed deployment tool {OdtLocalVersion} is up to date - nothing to do."));
                return;
            }

            var targets = DeploymentToolService.DeploymentTargets(RootFolder);

            Log(OdtLocalVersion is null
                ? Tr("Im Paket ist bisher keine setup.exe vorhanden.", "There is no setup.exe in the package yet.")
                : Tr($"Vorhanden ist Version {OdtLocalVersion}.", $"Version {OdtLocalVersion} is present."));
            Log(Tr($"Ziel ({targets.Count} Stelle(n) im Paket):", $"Target ({targets.Count} location(s) in the package):"));
            foreach (var target in targets) Log("  " + target);

            BusyText = Tr($"Deployment Tool {release.Version} wird geladen...",
                          $"Downloading deployment tool {release.Version}...");
            Log(Tr($"Lade {release.Url}", $"Downloading {release.Url}"));

            var extracted = await DeploymentToolService.DownloadAndExtractAsync(
                release, DeploymentToolService.DefaultWorkFolder);

            var extractedVersion = DeploymentToolService.ReadFileVersion(extracted);
            Log(Tr($"Entpackt: setup.exe {extractedVersion}", $"Extracted: setup.exe {extractedVersion}"));

            var count = DeploymentToolService.Deploy(extracted, targets);
            Log(Tr($"{count} Datei(en) im Paket ersetzt.", $"Replaced {count} file(s) in the package."));

            Log(Tr($"Deployment Tool {extractedVersion} liegt jetzt an {count} Stelle(n) im Paket.",
                   $"Deployment tool {extractedVersion} is now present at {count} location(s) in the package."));

            UiEnabled = true;
            await Scan();
        }
        catch (Exception ex)
        {
            ActivityLog.Error("UpdateDeploymentTool", ex);
            Log(Tr($"[FEHLER] Das Deployment Tool ließ sich nicht holen: {ex.Message}",
                   $"[ERROR] The deployment tool could not be fetched: {ex.Message}"));
            if (ActiveWindow is { } win)
                await MessageBox.ShowInfo(win,
                    Tr("Deployment Tool nicht geladen", "Deployment tool not downloaded"),
                    Tr($"Das Office Deployment Tool ließ sich nicht herunterladen oder entpacken:\n\n{ex.Message}\n\n" +
                       "Später noch einmal versuchen, oder die Datei über \"Downloadseite\" von Hand holen " +
                       "und die setup.exe in den Paketordner legen.",
                       $"The Office Deployment Tool could not be downloaded or extracted:\n\n{ex.Message}\n\n" +
                       "Try again later, or get the file manually via \"Download page\" and place " +
                       "setup.exe in the package folder."));
        }
        finally
        {
            CleanTemp();
            IsBusy = false;
            BusyText = "";
            UiEnabled = true;
        }
    }

    [RelayCommand]
    private void OpenDeploymentToolPage() => DeploymentToolService.OpenDownloadPage();

    // ------------------------------------------------------------ Weitere Befehle

    [RelayCommand]
    private async Task SelectRoot()
    {
        var window = ActiveWindow;
        if (window is null) return;

        var folders = await window.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = Tr("Paketordner wählen (enthält x32 und x64)",
                       "Select the package folder (contains x32 and x64)"),
            AllowMultiple = false
        });

        var path = folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
        if (!string.IsNullOrEmpty(path)) RootFolder = path;
    }

    [RelayCommand]
    private void ResetRoot() => RootFolder = SystemHelpers.GetApplicationDirectory();

    [RelayCommand]
    private void ToggleTheme() => IsLightTheme = !IsLightTheme;

    partial void OnIsLightThemeChanged(bool value)
    {
        OnPropertyChanged(nameof(ThemeIcon));
        var app = Avalonia.Application.Current;
        if (app is not null)
            app.RequestedThemeVariant = value
                ? Avalonia.Styling.ThemeVariant.Light
                : Avalonia.Styling.ThemeVariant.Dark;
    }

    [RelayCommand]
    private void Exit() => ActiveWindow?.Close();

    // ------------------------------------------------------------ Start der setup.exe

    /// <summary>
    /// true, solange ein Vorgang laeuft, den das Schliessen des Fensters im
    /// Hintergrund weiterlaufen liesse - das Fenster fragt dann vorher nach.
    /// </summary>
    public bool IsOperationRunning
    {
        get
        {
            try { return IsBatchRunning || _runningSetup is { HasExited: false }; }
            catch { return IsBatchRunning; }   // Vorgang bereits freigegeben, also beendet
        }
    }

    /// <summary>Das zuletzt gestartete Deployment Tool - nur fuer <see cref="IsOperationRunning"/>.</summary>
    private Process? _runningSetup;

    /// <summary>
    /// Vom Programm-Update gesetzt: Dort gehoert das Schliessen zum Ablauf,
    /// eine Rueckfrage waere fehl am Platz.
    /// </summary>
    public bool CloseWithoutAsking { get; private set; }

    public string CloseWhileBusyTitle => Tr("Es läuft noch ein Vorgang", "An operation is still running");

    public string CloseWhileBusyStay => Tr("Offen lassen", "Keep open");

    public string CloseWhileBusyLeave => Tr("Trotzdem schließen", "Close anyway");

    public string CloseWhileBusyText => Tr(
        "OfficeInstall arbeitet gerade noch.\n\n" +
        "Wird das Fenster jetzt geschlossen, läuft das Deployment Tool unsichtbar im Hintergrund " +
        "weiter - ein Download lässt sich dann weder verfolgen noch abbrechen, und ein Sammellauf " +
        "endet nach der laufenden Basis.\n\n" +
        "Trotzdem schließen?",
        "OfficeInstall is still working.\n\n" +
        "If the window is closed now, the deployment tool keeps running invisibly in the background - " +
        "a download can then neither be followed nor cancelled, and a batch run ends after the " +
        "current base.\n\n" +
        "Close anyway?");

    /// <summary>
    /// Fuer diese Sitzung trotz fehlender Signatur freigegebene setup.exe -
    /// damit ein Sammellauf nicht bei jeder Basis erneut fragt.
    /// </summary>
    private readonly HashSet<string> _acceptedSetups = new(StringComparer.OrdinalIgnoreCase);

    private static string SetupKey(string file)
    {
        try
        {
            var info = new FileInfo(file);
            return $"{info.FullName}|{info.Length}|{info.LastWriteTimeUtc.Ticks}";
        }
        catch { return file; }
    }

    /// <summary>
    /// Startet einen Download und legt vorher den Merkzettel an: Bis zur
    /// bestandenen Nachpruefung gilt nur, was jetzt schon vollstaendig da ist
    /// (siehe <see cref="OfflineSource.BeginDownload"/>). Kommt der Start nicht
    /// zustande, verschwindet ein eben erst angelegter Zettel wieder - sonst
    /// stuende "Download unvollstaendig" da, ohne dass je einer lief.
    /// </summary>
    private async Task<Process?> StartDownloadAsync(InstallPlan plan, string baseFolder, Window? window)
    {
        var created = OfflineSource.BeginDownload(baseFolder);
        try
        {
            var process = await StartSetupAsync(plan, window);
            if (process is null && created) OfflineSource.CompleteDownload(baseFolder);
            return process;
        }
        catch
        {
            if (created) OfflineSource.CompleteDownload(baseFolder);
            throw;
        }
    }

    /// <summary>
    /// Startet das Deployment Tool. Ist die setup.exe nicht gueltig von
    /// Microsoft signiert, wird vorher gefragt - sie laeuft mit
    /// Administratorrechten. Rueckgabe null heisst: nicht gestartet.
    /// </summary>
    private async Task<Process?> StartSetupAsync(InstallPlan plan, Window? window)
    {
        try
        {
            return _runningSetup = InstallRunner.Start(
                plan, allowUntrusted: _acceptedSetups.Contains(SetupKey(plan.SetupExecutable)));
        }
        catch (UntrustedSetupException ex)
        {
            Log(Tr($"[!] Die setup.exe ist nicht gültig von Microsoft signiert: {ex.Message}",
                   $"[!] setup.exe is not validly signed by Microsoft: {ex.Message}"));
            Log($"    {ex.File}");

            if (window is null) return null;

            var choice = await MessageBox.ShowChoice(window,
                Tr("setup.exe nicht von Microsoft signiert", "setup.exe not signed by Microsoft"),
                Tr($"Diese Datei würde jetzt mit Administratorrechten gestartet:\n{ex.File}\n\n" +
                   $"{ex.Message}\n\n" +
                   "Das echte Office Deployment Tool ist immer von Microsoft signiert. Am sichersten ist es, " +
                   "abzubrechen und die Datei über \"Deployment Tool laden\" neu zu holen.",
                   $"This file would now be started with administrator rights:\n{ex.File}\n\n" +
                   $"{ex.Message}\n\n" +
                   "The genuine Office Deployment Tool is always signed by Microsoft. The safest choice is " +
                   "to cancel and fetch the file again via \"Download deployment tool\"."),
                new MessageBox.Choice(Tr("Abbrechen", "Cancel"), Primary: true),
                new MessageBox.Choice(Tr("Trotzdem starten", "Start anyway"), Danger: true));

            if (choice != 1)
            {
                Log(Tr("Abgebrochen - die setup.exe wurde nicht gestartet.",
                       "Cancelled - setup.exe was not started."));
                return null;
            }

            Log(Tr("Auf ausdrücklichen Wunsch trotzdem gestartet.", "Started anyway on explicit request."));
            _acceptedSetups.Add(SetupKey(plan.SetupExecutable));
            return _runningSetup = InstallRunner.Start(plan, allowUntrusted: true);
        }
    }

    // ------------------------------------------------------------ Arbeitsordner

    /// <summary>
    /// Entfernt %TEMP%\OfficeInstall samt Inhalt.
    ///
    /// Dort liegen ausschliesslich Kopien, die waehrend eines Vorgangs
    /// gebraucht werden: die angepassten Konfigurationsdateien, bei der
    /// Online-Installation eine Kopie der setup.exe und beim Aktualisieren des
    /// Deployment Tools dessen Selbstentpacker. Nach dem Vorgang wird davon
    /// nichts mehr benoetigt.
    ///
    /// Protokolliert wird bewusst nur, was der Rede wert ist: ein Fehlschlag
    /// oder eine nennenswerte Menge. Ein paar Kilobyte Konfigurationsdateien
    /// waeren im Protokoll nur Rauschen.
    /// </summary>
    private void CleanTemp()
    {
        var result = TempWorkspace.Clear();

        if (result.Error is not null)
        {
            Log(Tr($"  [-] Arbeitsordner konnte nicht geleert werden: {result.Error}",
                   $"  [-] Could not clear the working folder: {result.Error}"));
        }
        else if (result.Removed && result.FreedBytes >= 1024 * 1024)
        {
            Log(Tr($"  Arbeitsdateien entfernt ({result.FreedText}).",
                   $"  Working files removed ({result.FreedText})."));
        }
    }

    /// <summary>
    /// Aufraeumen beim Schliessen des Fensters.
    ///
    /// Laeuft gerade noch ein Vorgang, wird nichts angefasst: Das Deployment
    /// Tool arbeitet dann noch mit der Konfigurationsdatei aus diesem Ordner.
    /// Der Rest verschwindet beim naechsten Start.
    /// </summary>
    public void CleanTempOnExit()
    {
        if (IsBusy || IsBatchRunning) return;
        TempWorkspace.Clear();
    }

    /// <summary>
    /// Legt VOR dem Start des Deployment Tools fest, was beobachtet wird, und
    /// misst den Ausgangsstand. Der gleiche Kanal unter der anderen Architektur
    /// dient als Vergleichsgroesse - siehe DownloadProgress.SiblingSourcePath.
    /// </summary>
    private static async Task<DownloadProgress.WatchPlan?> PlanProgress(string? sourcePath, Version? targetVersion)
    {
        if (string.IsNullOrWhiteSpace(sourcePath)) return null;
        try
        {
            return await Task.Run(() => DownloadProgress.Plan(
                sourcePath, targetVersion, DownloadProgress.SiblingSourcePath(sourcePath)));
        }
        catch { return null; }   // dann eben ohne Anzeige
    }

    /// <summary>
    /// Wartet auf das Deployment Tool und zeigt waehrenddessen den Fortschritt.
    ///
    /// Das Tool meldet beim Herunterladen von sich aus nichts - weder Fenster
    /// noch Ausgabe. Beobachtet wird deshalb der Zielordner; die Begruendung
    /// steht bei <see cref="DownloadProgress"/>.
    /// </summary>
    private async Task WaitWithProgress(Process process, DownloadProgress.WatchPlan? plan)
    {
        if (plan is not { } beobachtung)
        {
            await process.WaitForExitAsync();
            return;
        }

        using var stop = new CancellationTokenSource();

        // Progress<T> meldet auf dem Erzeugerkontext - also im UI-Faden.
        var melder = new Progress<DownloadProgressReport>(bericht =>
        {
            ProgressText = DownloadProgress.Describe(bericht);

            if (bericht.Percent is { } anteil)
            {
                ProgressValue = anteil;
                ProgressKnown = true;
            }
            else
            {
                ProgressKnown = false;
            }
        });

        var beobachter = DownloadProgress.WatchAsync(beobachtung, melder, stop.Token);

        try
        {
            await process.WaitForExitAsync();
        }
        finally
        {
            stop.Cancel();
            try { await beobachter; } catch { /* Ende der Beobachtung ist kein Fehler */ }

            ProgressText = "";
            ProgressKnown = false;
            ProgressValue = 0;
        }
    }

    // ------------------------------------------------------------ Helfer

    private static Window? ActiveWindow =>
        (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
}
