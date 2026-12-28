using System.Windows;
using Cardex.ViewModels;

namespace Cardex.Views;

public partial class PokedexWindow : Window
{
    public PokedexWindow(PokedexViewModel viewModel)
    {
        InitializeComponent();
        Owner = Application.Current.MainWindow;
        DataContext = viewModel;
        _ = viewModel.LoadAsync();
    }
}
