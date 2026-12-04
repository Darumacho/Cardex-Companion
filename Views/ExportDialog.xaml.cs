using System.Collections.ObjectModel;
using System.Windows;
using Cardex.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cardex.Views;

public enum ExportMode   { Collection, Wants, Duplicates, Missing }
public enum ExportFormat { Normal, Cardmarket, TcgPlayer }

// Un set à exporter ou non. IsChecked démarre à true (comportement par défaut inchangé : tout
// exporter) tant que l'utilisateur ne décoche rien.
public partial class ExportSetOption(string setId, string name) : ObservableObject
{
    public string SetId { get; } = setId;
    public string Name  { get; } = name;

    [ObservableProperty] private bool _isChecked = true;
}

// Une série ("bloc") de sets. Cocher/décocher cette case coche/décoche tous ses sets — pas de
// réflexion automatique inverse (si l'utilisateur décoche UN set à l'intérieur, la case du bloc ne
// se met pas à jour toute seule) : c'est volontairement un déclencheur d'action, pas un indicateur
// d'état, pour rester simple.
public partial class ExportSeriesOption : ObservableObject
{
    public string Name { get; }
    public ObservableCollection<ExportSetOption> Sets { get; }

    [ObservableProperty] private bool _isChecked = true;

    public ExportSeriesOption(string name, IEnumerable<ExportSetOption> sets)
    {
        Name = name;
        Sets = new ObservableCollection<ExportSetOption>(sets);
    }

    partial void OnIsCheckedChanged(bool value)
    {
        foreach (var set in Sets) set.IsChecked = value;
    }
}

public partial class ExportDialog : Window
{
    public ExportMode   SelectedMode   { get; private set; } = ExportMode.Collection;
    public ExportFormat SelectedFormat { get; private set; } = ExportFormat.Normal;

    public ObservableCollection<ExportSeriesOption> SeriesOptions { get; }

    // OneWayToSource depuis "Select All" dans le XAML (voir setter) : coche/décoche tout.
    public bool SelectAllChecked
    {
        set
        {
            foreach (var series in SeriesOptions)
                series.IsChecked = value;
        }
    }

    public HashSet<string> SelectedSetIds => SeriesOptions
        .SelectMany(s => s.Sets)
        .Where(set => set.IsChecked)
        .Select(set => set.SetId)
        .ToHashSet();

    // IsRealSeriesGroup exclut les groupes UI-only (Favorites/My Collection/All Sets header) qui
    // dupliqueraient des sets déjà listés dans leur vraie série — un "bloc" ici veut dire une
    // vraie série TCG (Scarlet & Violet, Sword & Shield...), pas un regroupement d'affichage.
    public ExportDialog(IEnumerable<SeriesViewModel> allSeries)
    {
        InitializeComponent();
        SeriesOptions = new ObservableCollection<ExportSeriesOption>(
            allSeries.Where(s => s.IsRealSeriesGroup).Select(s =>
                new ExportSeriesOption(s.SeriesName, s.Sets.Select(set => new ExportSetOption(set.SetId, set.Name)))));
        DataContext = this;

        // OneWayToSource ne pousse pas de valeur initiale depuis la source (rien à lire, juste un
        // setter) — sans ça la case démarrerait décochée malgré SeriesOptions tout cochés par défaut.
        CbSelectAll.IsChecked = true;
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        SelectedMode = RbWants.IsChecked == true      ? ExportMode.Wants
                     : RbDuplicates.IsChecked == true ? ExportMode.Duplicates
                     : RbMissing.IsChecked == true    ? ExportMode.Missing
                     : ExportMode.Collection;

        SelectedFormat = RbCardmarket.IsChecked == true ? ExportFormat.Cardmarket
                       : RbTcgPlayer.IsChecked == true  ? ExportFormat.TcgPlayer
                       : ExportFormat.Normal;

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
        => DialogResult = false;
}
