using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Cardex.ViewModels;

namespace Cardex.Views;

// Portage de Views/PokedexFormWindow.xaml.cs (WPF).
public partial class PokedexFormWindow : Window
{
    // Requis par le chargeur XAML Avalonia ; l'app passe par le constructeur ci-dessous.
    public PokedexFormWindow() => InitializeComponent();

    public PokedexFormWindow(PokedexFormViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    // WPF fixait Owner = la fenêtre Pokédex ouverte ; en Avalonia le propriétaire se passe à Show(owner).
    public new void Show()
    {
        var owner = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?
            .Windows.OfType<PokedexWindow>().FirstOrDefault();
        if (owner is not null) base.Show(owner);
        else base.Show();
    }
}
