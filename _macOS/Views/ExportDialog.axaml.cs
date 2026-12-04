using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Cardex.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cardex.Views;

public enum ExportMode   { Collection, Wants, Duplicates, Missing }
public enum ExportFormat { Normal, Cardmarket, TcgPlayer }

// Portage de Views/ExportDialog.xaml.cs (WPF) — voir ce fichier pour le détail des commentaires.
public partial class ExportSetOption(string setId, string name) : ObservableObject
{
    public string SetId { get; } = setId;
    public string Name  { get; } = name;

    [ObservableProperty] private bool _isChecked = true;
}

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

// Affichée par Dialogs.ExportOptionsAsync via ShowDialog<bool> (true = Export).
public partial class ExportDialog : Window
{
    public ExportMode   SelectedMode   { get; private set; } = ExportMode.Collection;
    public ExportFormat SelectedFormat { get; private set; } = ExportFormat.Normal;

    public ObservableCollection<ExportSeriesOption> SeriesOptions { get; }

    // Getter + liaison TwoWay (et non le setter seul en OneWayToSource comme côté WPF) : la case
    // démarre cochée en lisant cette valeur, sans dépendre d'une affectation locale de IsChecked
    // qui, en Avalonia, peut remplacer la liaison au lieu de la pousser vers la source.
    private bool _selectAllChecked = true;
    public bool SelectAllChecked
    {
        get => _selectAllChecked;
        set
        {
            _selectAllChecked = value;
            foreach (var series in SeriesOptions)
                series.IsChecked = value;
        }
    }

    public HashSet<string> SelectedSetIds => SeriesOptions
        .SelectMany(s => s.Sets)
        .Where(set => set.IsChecked)
        .Select(set => set.SetId)
        .ToHashSet();

    // Requis par le chargeur XAML Avalonia (sinon warning AVLN3001) ; l'app passe par le constructeur ci-dessous.
    public ExportDialog() : this([]) { }

    public ExportDialog(IEnumerable<SeriesViewModel> allSeries)
    {
        InitializeComponent();
        SeriesOptions = new ObservableCollection<ExportSeriesOption>(
            allSeries.Where(s => s.IsRealSeriesGroup).Select(s =>
                new ExportSeriesOption(s.SeriesName, s.Sets.Select(set => new ExportSetOption(set.SetId, set.Name)))));
        DataContext = this;
    }

    private void Export_Click(object? sender, RoutedEventArgs e)
    {
        SelectedMode = RbWants.IsChecked == true      ? ExportMode.Wants
                     : RbDuplicates.IsChecked == true ? ExportMode.Duplicates
                     : RbMissing.IsChecked == true    ? ExportMode.Missing
                     : ExportMode.Collection;

        SelectedFormat = RbCardmarket.IsChecked == true ? ExportFormat.Cardmarket
                       : RbTcgPlayer.IsChecked == true  ? ExportFormat.TcgPlayer
                       : ExportFormat.Normal;

        Close(true);
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e)
        => Close(false);
}
