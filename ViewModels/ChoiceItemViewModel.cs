using CommunityToolkit.Mvvm.ComponentModel;
using OfficeInstall.Services;

namespace OfficeInstall.ViewModels;

/// <summary>
/// Ein Eintrag zum An- und Abwaehlen in den Auswahlfenstern fuer Programme
/// und Sprachen. Die Beschriftung kommt zweisprachig herein und folgt dem
/// Sprachwechsel ueber <see cref="RefreshText"/>.
/// </summary>
public partial class ChoiceItemViewModel : ObservableObject
{
    private readonly string _nameDe;
    private readonly string _nameEn;

    public ChoiceItemViewModel(string id, string nameDe, string nameEn, bool isSelected)
    {
        Id = id;
        _nameDe = nameDe;
        _nameEn = nameEn;
        _isSelected = isSelected;
    }

    /// <summary>ExcludeApp-Kennung bzw. Sprachkennung (de-de, ...).</summary>
    public string Id { get; }

    public string Label => Loc.Tr(_nameDe, _nameEn);

    [ObservableProperty] private bool _isSelected;

    /// <summary>false, wenn der Eintrag gerade nichts bewirken wuerde (z.B. Korrekturhilfen einer ganz gewaehlten Sprache).</summary>
    [ObservableProperty] private bool _isAvailable = true;

    public void RefreshText() => OnPropertyChanged(nameof(Label));
}
