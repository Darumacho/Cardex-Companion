using Avalonia.Controls;
using Cardex.Platform;
using Cardex.ViewModels;

namespace Cardex.Views;

// Portage de Views/PokedexWindow.xaml.cs (WPF).
public partial class PokedexWindow : Window
{
    // Requis par le chargeur XAML Avalonia ; l'app passe par le constructeur ci-dessous.
    public PokedexWindow() => InitializeComponent();

    public PokedexWindow(PokedexViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        _ = viewModel.LoadAsync();

        // 1400x800 par défaut : réduit à l'écran courant si plus petit (MacBook 13").
        Opened += (_, _) =>
        {
            if (Screens.ScreenFromWindow(this) is not { } screen) return;
            var maxWidth = screen.WorkingArea.Width / screen.Scaling - 40;
            var maxHeight = screen.WorkingArea.Height / screen.Scaling - 40;
            if (Width > maxWidth) Width = Math.Max(MinWidth, maxWidth);
            if (Height > maxHeight) Height = Math.Max(MinHeight, maxHeight);
        };
    }

    // Les ViewModels appellent Show() comme côté WPF, où l'Owner était fixé dans le constructeur ;
    // en Avalonia le propriétaire se passe à Show(owner).
    public new void Show()
    {
        if (Dialogs.MainWindow is { } owner) base.Show(owner);
        else base.Show();
    }
}
