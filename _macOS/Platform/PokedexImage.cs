using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using SkiaSharp;

namespace Cardex.Platform;

// Images du Pokédex (voir PokedexWindow.axaml / PokedexFormWindow.axaml). Remplace à la fois :
//  - la liaison WPF Image.Source="{Binding SpritePath}" sur des chaînes "/Assets/..." ou "https://..."
//    (Avalonia ne convertit pas une string en image dans une liaison) ;
//  - Views/GifImageBehavior.cs (WPF) : AnimatedSource n'est joué que si IsAnimationEnabled est vrai
//    ET que l'URL se termine en .gif (les "animated" en APNG .png restent en statique, comme côté WPF).
// Utilisation :
//   <Image p:PokedexImage.Source="{Binding Front}"
//          p:PokedexImage.AnimatedSource="{Binding AnimatedFront}"
//          p:PokedexImage.IsAnimationEnabled="{Binding ...AnimatedSpritesEnabled}"/>
// Un asset absent (PNG non copiés depuis Windows, voir .gitignore) ou une URL injoignable laisse
// l'Image vide au lieu de lever une exception — un Source="avares://..." statique planterait la fenêtre.
public static class PokedexImage
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    // Petits sprites (~96 px) relus à chaque filtrage/défilement de la grille de 1025 espèces : cache
    // mémoire pour la session. Les GIF animés ne sont pas mis en cache (comme côté WPF).
    private static readonly ConcurrentDictionary<string, Bitmap?> StaticCache = new();

    public static readonly AttachedProperty<string?> SourceProperty =
        AvaloniaProperty.RegisterAttached<Image, string?>("Source", typeof(PokedexImage));

    public static readonly AttachedProperty<string?> AnimatedSourceProperty =
        AvaloniaProperty.RegisterAttached<Image, string?>("AnimatedSource", typeof(PokedexImage));

    public static readonly AttachedProperty<bool> IsAnimationEnabledProperty =
        AvaloniaProperty.RegisterAttached<Image, bool>("IsAnimationEnabled", typeof(PokedexImage));

    private static readonly AttachedProperty<object?> TokenProperty =
        AvaloniaProperty.RegisterAttached<Image, object?>("Token", typeof(PokedexImage));

    private static readonly AttachedProperty<DispatcherTimer?> TimerProperty =
        AvaloniaProperty.RegisterAttached<Image, DispatcherTimer?>("Timer", typeof(PokedexImage));

    public static string? GetSource(Image image) => image.GetValue(SourceProperty);
    public static void SetSource(Image image, string? value) => image.SetValue(SourceProperty, value);
    public static string? GetAnimatedSource(Image image) => image.GetValue(AnimatedSourceProperty);
    public static void SetAnimatedSource(Image image, string? value) => image.SetValue(AnimatedSourceProperty, value);
    public static bool GetIsAnimationEnabled(Image image) => image.GetValue(IsAnimationEnabledProperty);
    public static void SetIsAnimationEnabled(Image image, bool value) => image.SetValue(IsAnimationEnabledProperty, value);

    static PokedexImage()
    {
        SourceProperty.Changed.AddClassHandler<Image>((image, e) => _ = ApplyAsync(image));
        AnimatedSourceProperty.Changed.AddClassHandler<Image>((image, e) => _ = ApplyAsync(image));
        IsAnimationEnabledProperty.Changed.AddClassHandler<Image>((image, e) => _ = ApplyAsync(image));
    }

    private static async Task ApplyAsync(Image image)
    {
        StopTimer(image);
        var token = new object();
        image.SetValue(TokenProperty, token);

        // Laisse le XAML finir d'affecter les trois propriétés avant de décider quoi afficher.
        await Task.Yield();
        if (!ReferenceEquals(image.GetValue(TokenProperty), token)) return;

        var animatedUrl = GetAnimatedSource(image);
        if (GetIsAnimationEnabled(image) && !string.IsNullOrEmpty(animatedUrl)
            && animatedUrl.EndsWith(".gif", StringComparison.OrdinalIgnoreCase))
        {
            var frames = await LoadGifFramesAsync(animatedUrl);
            if (!ReferenceEquals(image.GetValue(TokenProperty), token)) return; // onglet changé entre-temps
            if (frames is { Count: > 1 })
            {
                StartAnimation(image, frames);
                return;
            }
            if (frames is { Count: 1 })
            {
                image.Source = frames[0].Bitmap;
                return;
            }
            // Échec réseau/décodage : on retombe sur le sprite statique ci-dessous.
        }

        var staticSource = GetSource(image);
        image.Source = null;
        if (string.IsNullOrEmpty(staticSource)) return;
        var bitmap = await LoadStaticAsync(staticSource);
        if (ReferenceEquals(image.GetValue(TokenProperty), token))
            image.Source = bitmap;
    }

    private static async Task<Bitmap?> LoadStaticAsync(string source)
    {
        if (StaticCache.TryGetValue(source, out var cached)) return cached;

        Bitmap? bitmap = null;
        try
        {
            if (source.StartsWith('/'))
            {
                var uri = new Uri($"avares://Cardex{source}");
                if (AssetLoader.Exists(uri))
                {
                    await using var stream = AssetLoader.Open(uri);
                    bitmap = new Bitmap(stream);
                }
            }
            else
            {
                var bytes = await Http.GetByteArrayAsync(source);
                bitmap = await Task.Run(() => new Bitmap(new MemoryStream(bytes)));
            }
        }
        catch { /* best-effort : Image vide */ }

        StaticCache[source] = bitmap;
        return bitmap;
    }

    private sealed record GifFrame(Bitmap Bitmap, TimeSpan Delay);

    // SKCodec gère lui-même la composition des frames "delta" (rectangle partiel + mode de disposal),
    // qui demandait un travail manuel côté WPF (voir GifImageBehavior.ComposeFrames) : chaque frame
    // est décodée par-dessus une copie de la frame dont elle dépend (RequiredFrame), ce qui donne
    // toujours une image pleine taille et évite l'effet de zoom/dézoom entre frames.
    private static async Task<List<GifFrame>?> LoadGifFramesAsync(string url)
    {
        try
        {
            var bytes = await Http.GetByteArrayAsync(url);
            return await Task.Run(() =>
            {
                using var codec = SKCodec.Create(new MemoryStream(bytes));
                if (codec is null) return null;

                var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
                var frameInfos = codec.FrameInfo;
                var frameCount = Math.Max(1, codec.FrameCount);
                var composed = new SKBitmap[frameCount];
                var result = new List<GifFrame>(frameCount);
                try
                {
                    for (var i = 0; i < frameCount; i++)
                    {
                        var required = frameCount > 1 ? frameInfos[i].RequiredFrame : -1;
                        var bmp = required >= 0 && composed[required] is { } prior ? prior.Copy() : new SKBitmap(info);
                        if (required < 0) bmp.Erase(SKColors.Transparent);

                        codec.GetPixels(info, bmp.GetPixels(), new SKCodecOptions(i, required));
                        composed[i] = bmp;

                        using var image = SKImage.FromBitmap(bmp);
                        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
                        var bitmap = new Bitmap(png.AsStream());
                        // Délai 0 ou absent : 100 ms, convention des navigateurs pour les GIF.
                        var delayMs = frameCount > 1 && frameInfos[i].Duration > 0 ? frameInfos[i].Duration : 100;
                        result.Add(new GifFrame(bitmap, TimeSpan.FromMilliseconds(Math.Max(20, delayMs))));
                    }
                }
                finally
                {
                    foreach (var bmp in composed) bmp?.Dispose();
                }
                return result;
            });
        }
        catch
        {
            return null;
        }
    }

    private static void StartAnimation(Image image, List<GifFrame> frames)
    {
        var index = 0;
        image.Source = frames[0].Bitmap;
        var timer = new DispatcherTimer { Interval = frames[0].Delay };
        timer.Tick += (_, _) =>
        {
            // Fenêtre fermée / onglet quitté : on arrête au lieu de tourner indéfiniment.
            if (TopLevel.GetTopLevel(image) is null) { StopTimer(image); return; }
            index = (index + 1) % frames.Count;
            image.Source = frames[index].Bitmap;
            timer.Interval = frames[index].Delay;
        };
        image.SetValue(TimerProperty, timer);
        timer.Start();
    }

    private static void StopTimer(Image image)
    {
        if (image.GetValue(TimerProperty) is { } timer)
        {
            timer.Stop();
            image.SetValue(TimerProperty, null);
        }
    }
}
