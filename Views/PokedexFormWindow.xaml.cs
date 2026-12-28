using System.Windows;
using Cardex.ViewModels;

namespace Cardex.Views;

public partial class PokedexFormWindow : Window
{
    public PokedexFormWindow(PokedexFormViewModel viewModel)
    {
        InitializeComponent();
        Owner = Application.Current.Windows.OfType<PokedexWindow>().FirstOrDefault();
        DataContext = viewModel;
    }
}
