using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using OfficeInstall.Services;

namespace OfficeInstall.ViewModels;

/// <summary>
/// Programm- und Sprachauswahl ueber der Produktliste.
///
/// Beides gilt fuer die naechste Installation aus diesem Fenster und wird nur
/// in die KOPIE der Vorlage geschrieben (siehe InstallCustomization). Die
/// XML-Dateien im Paket bleiben, wie sie sind - ein Vorlagen-Update kann also
/// nichts ueberschreiben, und beim naechsten Start gilt wieder die Vorlage.
/// </summary>
public partial class MainWindowViewModel
{
    public ObservableCollection<ChoiceItemViewModel> AppChoices { get; } = new(
        OfficeApps.All.Select(a => new ChoiceItemViewModel(a.Id, a.NameDe, a.NameEn, isSelected: true)));

    public ObservableCollection<ChoiceItemViewModel> LanguageChoices { get; } = new(
        OfficeLanguages.All.Select(l => new ChoiceItemViewModel(l.Culture, l.NameDe, l.NameEn, isSelected: false)));

    public ObservableCollection<ChoiceItemViewModel> ProofingChoices { get; } = new(
        OfficeLanguages.All.Select(l => new ChoiceItemViewModel(l.Culture, l.NameDe, l.NameEn, isSelected: false)));

    /// <summary>Sprachen der Vorlagen (bekannte Kennungen), Ausgangspunkt der Auswahl.</summary>
    private List<string> _templateLanguages = new();

    /// <summary>
    /// Gewaehlte Office-Sprachen in der Reihenfolge, in der sie dazukamen.
    /// Die erste ist die Hauptsprache - so bleibt die der Vorlage vorn, bis
    /// jemand sie abwaehlt.
    /// </summary>
    private readonly List<string> _languageOrder = new();

    /// <summary>Waehrend die Auswahl von Programmcode gesetzt wird, keine Regeln anwenden.</summary>
    private bool _choicesUpdating;

    private void InitChoices()
    {
        foreach (var item in AppChoices) item.PropertyChanged += OnAppChoiceChanged;
        foreach (var item in LanguageChoices) item.PropertyChanged += OnLanguageChoiceChanged;
        foreach (var item in ProofingChoices) item.PropertyChanged += OnProofingChoiceChanged;
    }

    // ------------------------------------------------------------ Programme

    private void OnAppChoiceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ChoiceItemViewModel.IsSelected) || sender is not ChoiceItemViewModel item) return;

        // Mindestens ein Programm muss bleiben - sonst installiert das
        // Deployment Tool ein leeres Office. Zurueckgesetzt wird nach dem
        // Klick, sonst bliebe der Knopf optisch ausgeschaltet.
        if (!_choicesUpdating && !item.IsSelected && !AppChoices.Any(a => a.IsSelected))
            Dispatcher.UIThread.Post(() => item.IsSelected = true);

        RefreshChoiceLabels();
    }

    [RelayCommand]
    private void SelectAllApps() => SetApps(_ => true);

    [RelayCommand]
    private void SelectEssentialApps()
        => SetApps(id => OfficeApps.Essentials.Contains(id, StringComparer.OrdinalIgnoreCase));

    private void SetApps(Func<string, bool> selected)
    {
        _choicesUpdating = true;
        try
        {
            foreach (var item in AppChoices) item.IsSelected = selected(item.Id);
        }
        finally
        {
            _choicesUpdating = false;
        }
        RefreshChoiceLabels();
    }

    public bool AppSelectionIsCustom => AppChoices.Any(a => !a.IsSelected);

    public string AppSelectionLabel
    {
        get
        {
            var selected = AppChoices.Where(a => a.IsSelected).ToList();
            if (selected.Count == AppChoices.Count) return Tr("Programme: alle", "Apps: all");
            // Kurz halten - der Knopf teilt sich die Zeile mit der Suche.
            if (selected.Count <= 3)
                return Tr("Nur ", "Only ") + string.Join(", ", selected.Select(a => a.Label));
            return Tr($"Programme: {selected.Count} von {AppChoices.Count}",
                      $"Apps: {selected.Count} of {AppChoices.Count}");
        }
    }

    public string AppSelectionTip => Tr(
        "Welche Office-Programme installiert werden.\n" +
        "Gilt für Installationen aus diesem Fenster; die XML-Vorlagen im Paket bleiben unverändert. " +
        "Was eine Vorlage ohnehin weglässt (z. B. Skype for Business), bleibt weggelassen.",
        "Which Office apps get installed.\n" +
        "Applies to installations from this window; the XML templates in the package stay unchanged. " +
        "What a template already leaves out (e.g. Skype for Business) stays out.");

    public string AppsFlyoutTitle   => Tr("Diese Programme installieren", "Install these apps");
    public string AppsFlyoutNote    => Tr("Blau = wird installiert. Mindestens eines bleibt gewählt.",
                                          "Blue = gets installed. At least one stays selected.");
    public string BtnAppsAll        => Tr("Alle", "All");
    public string BtnAppsEssentials => Tr("Nur Word, Excel, PowerPoint", "Only Word, Excel, PowerPoint");

    // ------------------------------------------------------------ Sprachen

    private void OnLanguageChoiceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ChoiceItemViewModel.IsSelected) || sender is not ChoiceItemViewModel item) return;

        if (item.IsSelected)
        {
            if (!_languageOrder.Contains(item.Id, StringComparer.OrdinalIgnoreCase)) _languageOrder.Add(item.Id);
        }
        else
        {
            _languageOrder.RemoveAll(id => string.Equals(id, item.Id, StringComparison.OrdinalIgnoreCase));

            // Mindestens eine Office-Sprache muss bleiben (ausser die
            // Vorlagen nennen gar keine bekannte - dann gilt die Vorlage).
            if (!_choicesUpdating && _languageOrder.Count == 0 && _templateLanguages.Count > 0)
                Dispatcher.UIThread.Post(() => item.IsSelected = true);
        }

        // Wer eine Sprache ganz bekommt, hat ihre Korrekturhilfen schon.
        if (ProofingChoices.FirstOrDefault(p => p.Id == item.Id) is { } proofing)
        {
            proofing.IsAvailable = !item.IsSelected;
            if (item.IsSelected) proofing.IsSelected = false;
        }

        RefreshChoiceLabels();
    }

    private void OnProofingChoiceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ChoiceItemViewModel.IsSelected)) RefreshChoiceLabels();
    }

    /// <summary>
    /// Nach dem Durchsuchen: Ausgangspunkt sind die Sprachen der Vorlagen.
    /// Hat jemand schon etwas gewaehlt, bleibt das stehen.
    /// </summary>
    private void ApplyTemplateLanguages(IEnumerable<string?> templateLanguages)
    {
        var known = templateLanguages
            .Where(c => c is not null && OfficeLanguages.Find(c) is not null)
            .Select(c => OfficeLanguages.Find(c!)!.Culture)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var untouched = !LanguagesChanged && !ProofingChoices.Any(p => p.IsSelected);
        _templateLanguages = known;
        if (untouched) ResetLanguages();
        else RefreshChoiceLabels();
    }

    /// <summary>"Wie Vorlage": Sprachen der Vorlagen, keine Korrekturhilfen.</summary>
    [RelayCommand]
    private void ResetLanguages()
    {
        _choicesUpdating = true;
        try
        {
            foreach (var item in ProofingChoices) item.IsSelected = false;
            foreach (var item in LanguageChoices) item.IsSelected = false;
            _languageOrder.Clear();
            foreach (var culture in _templateLanguages)
                if (LanguageChoices.FirstOrDefault(l => l.Id == culture) is { } item) item.IsSelected = true;
        }
        finally
        {
            _choicesUpdating = false;
        }
        RefreshChoiceLabels();
    }

    /// <summary>true, wenn die gewaehlten Office-Sprachen von den Vorlagen abweichen.</summary>
    private bool LanguagesChanged
        => _languageOrder.Count > 0 &&
           (_languageOrder.Count != _templateLanguages.Count ||
            !_languageOrder.All(c => _templateLanguages.Contains(c, StringComparer.OrdinalIgnoreCase)) ||
            !string.Equals(_languageOrder[0], _templateLanguages.FirstOrDefault(), StringComparison.OrdinalIgnoreCase));

    public bool LanguageSelectionIsCustom => LanguagesChanged || ProofingChoices.Any(p => p.IsSelected);

    private string LanguageName(string culture)
        => LanguageChoices.FirstOrDefault(l => l.Id == culture)?.Label ?? culture;

    public string LanguageSelectionLabel
    {
        get
        {
            var proofing = ProofingChoices.Count(p => p.IsSelected);
            var text = _languageOrder.Count switch
            {
                0 => Tr("Sprache: wie Vorlage", "Language: as template"),
                1 => Tr("Sprache: ", "Language: ") + LanguageName(_languageOrder[0]),
                _ => Tr("Sprachen: ", "Languages: ") + LanguageName(_languageOrder[0]) + $" +{_languageOrder.Count - 1}"
            };
            if (proofing > 0)
                text += Tr($" · Korrektur +{proofing}", $" · proofing +{proofing}");
            return text;
        }
    }

    public string LanguageSelectionTip => Tr(
        "Office-Sprachen (ganze Oberfläche) und zusätzlich nur Korrekturhilfen " +
        "(Rechtschreibung, Grammatik, Silbentrennung).\n" +
        "Gilt für Installationen und für \"Offline laden\" aus diesem Fenster; die XML-Vorlagen bleiben unverändert.\n" +
        "Fehlen gewählte Sprachen im Offline-Bestand, installiert Automatik online - " +
        "\"Offline erneuern\" lädt sie in den Bestand nach.",
        "Office languages (full user interface) and additional proofing tools only " +
        "(spelling, grammar, hyphenation).\n" +
        "Applies to installations and to \"Download offline\" from this window; the XML templates stay unchanged.\n" +
        "If selected languages are missing from the offline files, automatic mode installs online - " +
        "\"Refresh offline\" adds them to the offline files.");

    public string LanguagesFlyoutTitle => Tr("Office-Sprachen", "Office languages");

    public string LanguagesPrimaryNote => _languageOrder.Count > 0
        ? Tr($"Hauptsprache: {LanguageName(_languageOrder[0])} (die zuerst gewählte)",
             $"Primary language: {LanguageName(_languageOrder[0])} (the first one selected)")
        : Tr("Wie in der Vorlage.", "As in the template.");

    public string ProofingFlyoutTitle => Tr("Zusätzlich nur Korrekturhilfen", "Additional proofing tools only");
    public string ProofingFlyoutNote  => Tr("Rechtschreibung, Grammatik, Silbentrennung - ohne die Oberfläche.",
                                            "Spelling, grammar, hyphenation - without the user interface.");
    public string BtnLanguagesReset   => Tr("Wie Vorlage", "As template");

    // ------------------------------------------------------------ Gemeinsam

    private void RefreshChoiceLabels()
    {
        OnPropertyChanged(nameof(AppSelectionLabel));
        OnPropertyChanged(nameof(AppSelectionIsCustom));
        OnPropertyChanged(nameof(LanguageSelectionLabel));
        OnPropertyChanged(nameof(LanguageSelectionIsCustom));
        OnPropertyChanged(nameof(LanguagesPrimaryNote));
    }

    private void RefreshChoiceTexts()
    {
        foreach (var item in AppChoices.Concat(LanguageChoices).Concat(ProofingChoices)) item.RefreshText();
        RefreshChoiceLabels();
    }

    /// <summary>
    /// Die aktuelle Auswahl als Angabe fuer die Kopie der Vorlage - oder null,
    /// wenn alles wie in der Vorlage bleibt.
    /// </summary>
    private InstallCustomization? BuildCustomization()
    {
        var excluded = AppChoices.Where(a => !a.IsSelected).Select(a => a.Id).ToList();
        var proofing = ProofingChoices.Where(p => p.IsSelected && p.IsAvailable).Select(p => p.Id).ToList();

        var customization = new InstallCustomization(
            excluded.Count > 0 ? excluded : null,
            LanguagesChanged ? _languageOrder.ToList() : null,
            proofing.Count > 0 ? proofing : null);

        return customization.IsEmpty ? null : customization;
    }

    /// <summary>
    /// Sprachen fuer das Herunterladen - oder null, wenn die Vorlage gilt.
    ///
    /// Die Sprachen der Vorlagen kommen dabei IMMER mit: Wer einmal nur mit
    /// Franzoesisch laedt und alte Staende loeschen laesst, haette sonst einen
    /// Bestand ohne Deutsch - und jede normale Installation nach Vorlage
    /// scheiterte offline. Zusaetzliche Sprachen kosten nur Platz.
    /// </summary>
    private InstallCustomization? BuildDownloadLanguages()
    {
        var languages = BuildCustomization()?.LanguagesOnly();
        if (languages?.Languages is { Count: > 0 } chosen)
            languages = languages with
            {
                Languages = _templateLanguages.Concat(chosen)
                                              .Distinct(StringComparer.OrdinalIgnoreCase)
                                              .ToList()
            };
        return languages;
    }

    /// <summary>Protokollzeilen zur Auswahl - leer, wenn alles wie in der Vorlage bleibt.</summary>
    private void LogCustomization(InstallCustomization? customization, bool includeApps = true)
    {
        if (customization is null) return;

        if (includeApps && customization.ExcludedApps is { Count: > 0 } apps)
            Log(Tr($"Ohne diese Programme: {string.Join(", ", apps.Select(AppName))}",
                   $"Without these apps: {string.Join(", ", apps.Select(AppName))}"));

        if (customization.Languages is { Count: 1 } single)
            Log(Tr($"Sprache: {single[0]}", $"Language: {single[0]}"));
        else if (customization.Languages is { Count: > 1 } languages)
            Log(Tr($"Sprachen: {string.Join(", ", languages)} (Hauptsprache {languages[0]})",
                   $"Languages: {string.Join(", ", languages)} (primary {languages[0]})"));

        if (customization.ProofingLanguages is { Count: > 0 } proofing)
            Log(Tr($"Korrekturhilfen: {string.Join(", ", proofing)}",
                   $"Proofing tools: {string.Join(", ", proofing)}"));
    }

    /// <summary>Zeile fuer die Rueckfrage vor dem Laden - leer ohne eigene Sprachauswahl.</summary>
    private static string LanguagesForDownloadText(InstallCustomization? languages)
    {
        if (languages is null) return "";
        var teile = new List<string>();
        if (languages.Languages is { Count: > 0 } office) teile.Add(string.Join(", ", office));
        if (languages.ProofingLanguages is { Count: > 0 } proofing)
            teile.Add(Loc.Tr($"Korrekturhilfen {string.Join(", ", proofing)}", $"proofing tools {string.Join(", ", proofing)}"));
        return Loc.Tr($"\nMit den gewählten Sprachen: {string.Join(" + ", teile)}",
                      $"\nWith the selected languages: {string.Join(" + ", teile)}");
    }

    private static string AppName(string id)
        => OfficeApps.Find(id) is { } app ? Loc.Tr(app.NameDe, app.NameEn) : id;
}
