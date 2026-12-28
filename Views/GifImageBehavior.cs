using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Cardex.Views;

// Attache à un <Image> la logique "sprite animé si possible, sinon statique" du Pokédex (voir
// PokedexWindow.xaml, section Game Sprites). AnimatedSource n'est joué que si IsAnimationEnabled est
// vrai ET que l'URL se termine en .gif (certaines générations exposent un "animated" qui est en
// réalité un APNG .png — WPF ne sait pas le décoder frame par frame, donc on reste en statique pour
// celles-là plutôt que de faire semblant). Pas de cache disque ici (contrairement à
// ImageCacheService) : les GIF sont petits et rarement consultés plusieurs fois dans la même session.
public static class GifImageBehavior
{
    public static readonly DependencyProperty StaticSourceProperty = DependencyProperty.RegisterAttached(
        "StaticSource", typeof(string), typeof(GifImageBehavior), new PropertyMetadata(null, OnAnyChanged));

    public static readonly DependencyProperty AnimatedSourceProperty = DependencyProperty.RegisterAttached(
        "AnimatedSource", typeof(string), typeof(GifImageBehavior), new PropertyMetadata(null, OnAnyChanged));

    public static readonly DependencyProperty IsAnimationEnabledProperty = DependencyProperty.RegisterAttached(
        "IsAnimationEnabled", typeof(bool), typeof(GifImageBehavior), new PropertyMetadata(false, OnAnyChanged));

    private static readonly DependencyProperty TokenProperty = DependencyProperty.RegisterAttached(
        "Token", typeof(object), typeof(GifImageBehavior), new PropertyMetadata(null));

    private static readonly DependencyProperty TimerProperty = DependencyProperty.RegisterAttached(
        "Timer", typeof(DispatcherTimer), typeof(GifImageBehavior), new PropertyMetadata(null));

    private static readonly HttpClient Http = new();

    public static void SetStaticSource(Image image, string? value) => image.SetValue(StaticSourceProperty, value);
    public static string? GetStaticSource(Image image) => (string?)image.GetValue(StaticSourceProperty);
    public static void SetAnimatedSource(Image image, string? value) => image.SetValue(AnimatedSourceProperty, value);
    public static string? GetAnimatedSource(Image image) => (string?)image.GetValue(AnimatedSourceProperty);
    public static void SetIsAnimationEnabled(Image image, bool value) => image.SetValue(IsAnimationEnabledProperty, value);
    public static bool GetIsAnimationEnabled(Image image) => (bool)image.GetValue(IsAnimationEnabledProperty);

    private static void OnAnyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is Image image) _ = ApplyAsync(image);
    }

    private static async Task ApplyAsync(Image image)
    {
        StopTimer(image);
        var token = new object();
        image.SetValue(TokenProperty, token);

        var animatedUrl = GetAnimatedSource(image);
        var staticUrl = GetStaticSource(image);
        var enabled = GetIsAnimationEnabled(image);

        if (enabled && !string.IsNullOrEmpty(animatedUrl) && animatedUrl.EndsWith(".gif", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var bytes = await Http.GetByteArrayAsync(animatedUrl);
                if (!ReferenceEquals(image.GetValue(TokenProperty), token)) return; // onglet changé entre-temps

                using var stream = new MemoryStream(bytes);
                var decoder = new GifBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                if (decoder.Frames.Count > 1)
                {
                    PlayFrames(image, decoder.Frames, token);
                    return;
                }
                image.Source = decoder.Frames.Count == 1 ? ConvertFrame(decoder.Frames[0]) : null;
                return;
            }
            catch
            {
                // Échec réseau/décodage GIF : on retombe sur le sprite statique ci-dessous.
            }
        }

        try
        {
            image.Source = string.IsNullOrEmpty(staticUrl) ? null : new BitmapImage(new Uri(staticUrl, UriKind.RelativeOrAbsolute));
        }
        catch
        {
            image.Source = null;
        }
    }

    // De nombreux GIF (dont ceux-ci) n'encodent, au-delà de la frame 0, qu'un petit rectangle
    // "delta" (ex. 18x6 px dans un canevas 56x56) plutôt que l'image complète — c'est une
    // optimisation standard du format. Assigner cette frame brute telle quelle à Image.Source la
    // fait s'étirer pour remplir la Height fixée, produisant un effet de zoom/dézoom à chaque
    // changement de frame (bug rapporté). Il faut donc composer chaque frame sur un canevas de
    // taille fixe (celle de la frame 0, par convention la frame complète) à son décalage propre,
    // en respectant le mode de disposal de la frame précédente, et toujours afficher ce canevas
    // composé (jamais la frame brute) pour garder une taille constante à l'écran.
    private static void PlayFrames(Image image, System.Collections.ObjectModel.ReadOnlyCollection<BitmapFrame> frames, object token)
    {
        var canvasWidth = frames[0].PixelWidth;
        var canvasHeight = frames[0].PixelHeight;

        RenderTargetBitmap? canvas = null;
        RenderTargetBitmap? beforeCurrent = null;
        var currentDisposal = 0;
        var currentRect = new Rect(0, 0, canvasWidth, canvasHeight);

        void Advance(int i)
        {
            var frame = frames[i];
            var (left, top, disposal) = GetFrameInfo(frame);

            if (i > 0)
            {
                canvas = currentDisposal switch
                {
                    2 => ClearRegion(canvas, canvasWidth, canvasHeight, currentRect), // restore to background
                    3 => beforeCurrent, // restore to previous
                    _ => canvas, // unspecified/do not dispose : accumulation
                };
            }

            beforeCurrent = canvas;
            canvas = DrawOnto(canvas, frame, left, top, canvasWidth, canvasHeight);
            currentDisposal = disposal;
            currentRect = new Rect(left, top, frame.PixelWidth, frame.PixelHeight);

            image.Source = canvas;
        }

        var index = 0;
        var timer = new DispatcherTimer();
        timer.Tick += (_, _) =>
        {
            if (!ReferenceEquals(image.GetValue(TokenProperty), token))
            {
                timer.Stop();
                return;
            }
            index = (index + 1) % frames.Count;
            if (index == 0) { canvas = null; beforeCurrent = null; currentDisposal = 0; currentRect = new Rect(0, 0, canvasWidth, canvasHeight); }
            Advance(index);
            timer.Interval = GetFrameDelay(frames[index]);
        };

        Advance(0);
        timer.Interval = GetFrameDelay(frames[0]);
        image.SetValue(TimerProperty, timer);
        timer.Start();
    }

    private static RenderTargetBitmap DrawOnto(RenderTargetBitmap? canvas, BitmapFrame frame, int left, int top, int canvasWidth, int canvasHeight)
    {
        var result = new RenderTargetBitmap(canvasWidth, canvasHeight, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var fullRect = new Rect(0, 0, canvasWidth, canvasHeight);
            if (canvas is not null) dc.DrawImage(canvas, fullRect);
            dc.DrawImage(ConvertFrame(frame), new Rect(left, top, frame.PixelWidth, frame.PixelHeight));
        }
        result.Render(visual);
        result.Freeze();
        return result;
    }

    private static RenderTargetBitmap ClearRegion(RenderTargetBitmap? source, int canvasWidth, int canvasHeight, Rect holeRect)
    {
        var result = new RenderTargetBitmap(canvasWidth, canvasHeight, 96, 96, PixelFormats.Pbgra32);
        if (source is null) return result;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var fullRect = new Rect(0, 0, canvasWidth, canvasHeight);
            var keepGeometry = new CombinedGeometry(GeometryCombineMode.Exclude,
                new RectangleGeometry(fullRect), new RectangleGeometry(holeRect));
            dc.PushClip(keepGeometry);
            dc.DrawImage(source, fullRect);
            dc.Pop();
        }
        result.Render(visual);
        result.Freeze();
        return result;
    }

    // Les frames indexées (palette) d'un GifBitmapDecoder se résolvent parfois mal quand on les
    // assigne telles quelles (couleurs corrompues/aléatoires observé en test) — limitation connue
    // de WPF. Convertir chaque frame en Bgra32 force une résolution correcte de la palette.
    private static BitmapSource ConvertFrame(BitmapFrame frame)
    {
        var converted = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
        converted.Freeze();
        return converted;
    }

    private static (int Left, int Top, int Disposal) GetFrameInfo(BitmapFrame frame)
    {
        int left = 0, top = 0, disposal = 0;
        try
        {
            if (frame.Metadata is BitmapMetadata metadata)
            {
                if (metadata.GetQuery("/imgdesc/Left") is { } l) left = Convert.ToInt32(l);
                if (metadata.GetQuery("/imgdesc/Top") is { } t) top = Convert.ToInt32(t);
                if (metadata.GetQuery("/grctlext/Disposal") is { } d) disposal = Convert.ToInt32(d);
            }
        }
        catch
        {
            // Métadonnée absente/illisible : traité comme une frame pleine page sans disposal spécial.
        }
        return (left, top, disposal);
    }

    private static TimeSpan GetFrameDelay(BitmapFrame frame)
    {
        try
        {
            if (frame.Metadata is BitmapMetadata metadata && metadata.GetQuery("/grctlext/Delay") is { } delayValue)
            {
                var ms = Convert.ToInt32(delayValue) * 10;
                return TimeSpan.FromMilliseconds(ms > 0 ? ms : 100);
            }
        }
        catch
        {
            // Métadonnée absente/illisible pour cette frame : délai par défaut ci-dessous.
        }
        return TimeSpan.FromMilliseconds(100);
    }

    private static void StopTimer(Image image)
    {
        if (image.GetValue(TimerProperty) is DispatcherTimer timer)
        {
            timer.Stop();
            image.SetValue(TimerProperty, null);
        }
    }
}
