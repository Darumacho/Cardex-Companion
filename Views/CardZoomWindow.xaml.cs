using Cardex.Services;
using System.Windows;
using System.Windows.Input;

namespace Cardex.Views;

public partial class CardZoomWindow : Window
{
    private readonly string _imageUrl;
    private readonly string _fallbackUrl;
    private readonly ImageCacheService _imageCache;
    private readonly string _cardId;

    // Une seule fenêtre de zoom par carte : on réactive celle déjà ouverte.
    private static readonly Dictionary<string, CardZoomWindow> _openWindows = new();

    public static void ShowFor(string name, string number, string? rarity, string imageUrl, string fallbackUrl, string cardId, ImageCacheService imageCache)
    {
        if (_openWindows.TryGetValue(cardId, out var existing))
        {
            if (existing.WindowState == WindowState.Minimized) existing.WindowState = WindowState.Normal;
            existing.Activate();
            return;
        }
        var win = new CardZoomWindow(name, number, rarity, imageUrl, fallbackUrl, cardId, imageCache);
        _openWindows[cardId] = win;
        win.Closed += (_, _) => _openWindows.Remove(cardId);
        win.Show();
    }

    private CardZoomWindow(string name, string number, string? rarity, string imageUrl, string fallbackUrl, string cardId, ImageCacheService imageCache)
    {
        InitializeComponent();
        _imageUrl = imageUrl;
        _fallbackUrl = fallbackUrl;
        _imageCache = imageCache;
        _cardId = $"zoom_{cardId}";

        CardName.Text = name;
        CardDetails.Text = $"N° {number}" + (rarity is not null ? $"  ·  {rarity}" : "");

        Owner = Application.Current.MainWindow;
        MaxHeight = SystemParameters.WorkArea.Height - 20;
        Loaded += async (_, _) => await LoadImageAsync();
    }

    private async Task LoadImageAsync()
    {
        var bmp = await _imageCache.GetFullResImageAsync(_imageUrl, _cardId);
        // Pas de vraie image "large" pour ce set (ex. catalogue japonais) : l'URL "_hires" devinée
        // n'existe pas (404) — on retombe sur l'image disponible (small) plutôt que de rester
        // bloqué sur "Loading...".
        if (bmp is null && _fallbackUrl != _imageUrl)
            bmp = await _imageCache.GetFullResImageAsync(_fallbackUrl, $"{_cardId}_fallback");
        if (bmp is not null)
        {
            CardImage.Source = bmp;
            LoadingText.Visibility = Visibility.Collapsed;
            _ = Dispatcher.BeginInvoke(EnsureOnScreen, System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }

    private void EnsureOnScreen()
    {
        var workArea = SystemParameters.WorkArea;
        if (Top + ActualHeight > workArea.Bottom)
            Top = Math.Max(workArea.Top + 8, workArea.Bottom - ActualHeight - 8);
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => Close();
    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Close(); return; }
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (Application.Current.MainWindow is MainWindow mw)
            {
                mw.FocusSearch();
                e.Handled = true;
            }
        }
    }
}
