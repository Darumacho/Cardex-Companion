using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Cardex.Services;
using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;

namespace Cardex.ViewModels;

public partial class CardViewModel : ObservableObject
{
    private readonly ImageCacheService _imageCache;

    public string CardId { get; }
    public string Name { get; }
    public string Number { get; }
    public string SetId { get; }
    public string ImageUrl { get; }
    public string? ImageLargeUrl { get; }
    public string? Rarity { get; }
    public string? Supertype { get; }
    public string? Subtypes { get; }

    // Vrai pour les cartes du catalogue japonais — détermine quelles tables EN.../Jp... utiliser
    // pour la persistance de la possession (voir MainViewModel.OnCardQuantityChangedAsync et
    // consorts, étape 2 du catalogue japonais, [[project_japanese_sets]]).
    public bool IsJapanese { get; }

    // Clé de cache disque (ImageCacheService, fichiers nommés par cette clé) : plusieurs SetId JP
    // sont identiques à des SetId EN (ex. "neo1" pour Neo Genesis, confirmé en direct sur l'API),
    // mais pas forcément les CardId (numérotation parfois différente selon le set) — le préfixe
    // "jp_" évite dans tous les cas une éventuelle réutilisation silencieuse d'une image EN déjà en
    // cache pour une carte JP de même id (signalé par l'utilisateur sur le bloc "Neo").
    private string ImageCacheKey => IsJapanese ? $"jp_{CardId}" : CardId;

    [ObservableProperty] private Bitmap? _cardImage;
    [ObservableProperty] private bool _isLoadingImage;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowWantedBorder))]
    private bool _isWanted;
    [ObservableProperty] private bool _isExcluded;
    [ObservableProperty] private bool _isHolo;
    [ObservableProperty] private bool _is1stEdition;

    // Le tampon "1st Edition" n'existe que sur les tirages Wizards (Base à Neo Destiny inclus,
    // voir MainViewModel.BuildCardViewModels) — figé à la construction de la carte, jamais
    // recalculé ensuite (un set ne change pas d'ère). La case correspondante dans MainWindow.xaml
    // est masquée entièrement (pas juste décochée/désactivée) pour les sets hors de cette plage.
    public bool SupportsFirstEdition { get; }

    // Surlignage temporaire après navigation depuis la recherche globale (voir
    // MainViewModel.OpenSearchResultAsync / ScrollToCardRequested) — remis à false par le
    // code-behind après quelques secondes.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowOwnedBorder))]
    [NotifyPropertyChangedFor(nameof(ShowWantedBorder))]
    private bool _isHighlighted;

    // Les classes de style "owned"/"wanted" (Border.card.owned/.wanted dans MainWindow.axaml) ne
    // doivent pas s'appliquer en même temps que "highlighted" : contrairement à WPF (ordre de
    // déclaration déterministe), la spécificité CSS d'Avalonia donne la priorité à
    // Border.card.owned.wanted (3 classes) même si .highlighted est déclaré après — neutraliser les
    // classes owned/wanted à la source est plus fiable que de jouer sur l'ordre des styles.
    public bool ShowOwnedBorder  => IsOwned  && !IsHighlighted;
    public bool ShowWantedBorder => IsWanted && !IsHighlighted;

    // Some fallback sets (see TCGdex) don't have an image URL at all for certain cards.
    public bool HasNoImage => string.IsNullOrEmpty(ImageUrl);
    [ObservableProperty] private int _deckQuantity;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TagBrush))]
    private TagViewModel? _selectedTag;

    public Avalonia.Media.SolidColorBrush? TagBrush =>
        SelectedTag?.Id > 0 ? SelectedTag.Brush : null;

    public Func<CardViewModel, TagViewModel?, Task>? OnTagChanged { get; set; }

    partial void OnSelectedTagChanged(TagViewModel? value)
    {
        if (OnTagChanged is not null)
            _ = OnTagChanged(this, value?.Id > 0 ? value : null);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CmLowText))]
    [NotifyPropertyChangedFor(nameof(CmTooltip))]
    private decimal? _cmLow;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TcgLowText))]
    [NotifyPropertyChangedFor(nameof(TcgTooltip))]
    private decimal? _tcgLow;

    public DateTime? PricesUpdatedAt { get; set; }
    public string? CmUrl { get; set; }
    public string? TcgUrl { get; set; }
    public string? ShortCode { get; set; }

    public string CmLowText   => CmLow.HasValue  ? $"€{CmLow.Value:F2}"  : "—";
    public string TcgLowText  => TcgLow.HasValue ? $"${TcgLow.Value:F2}" : "—";
    public string CmTooltip   => $"Cardmarket : {CmLowText}\nClick to visit the card's page";
    public string TcgTooltip  => $"TCGPlayer : {TcgLowText}\nClick to visit the card's page";
    public bool HasMultiple   => _quantity > 1;

    private int _quantity;
    private bool _isOwned;

    public int Quantity
    {
        get => _quantity;
        set
        {
            int clamped = Math.Max(0, value);
            if (!SetProperty(ref _quantity, clamped)) return;
            OnPropertyChanged(nameof(HasMultiple));
            OnPropertyChanged(nameof(TriggerLabel));
            OnPropertyChanged(nameof(TotalLabel));
            var shouldBeOwned = _quantity > 0;
            if (_isOwned != shouldBeOwned)
            {
                SetProperty(ref _isOwned, shouldBeOwned, nameof(IsOwned));
                OnPropertyChanged(nameof(ShowOwnedBorder));
            }
        }
    }

    public bool IsOwned
    {
        get => _isOwned;
        set
        {
            if (!SetProperty(ref _isOwned, value)) return;
            OnPropertyChanged(nameof(ShowOwnedBorder));
            if (IsMultiLanguageMode)
            {
                if (value)
                {
                    if (Quantity == 0)
                    {
                        var en = LanguageRows.FirstOrDefault(r => r.Code == "EN") ?? LanguageRows.FirstOrDefault();
                        if (en is not null) en.Quantity = 1;
                    }
                }
                else
                {
                    foreach (var row in LanguageRows) row.Quantity = 0;
                }
            }
            else
            {
                if (value && _quantity == 0)
                    SetProperty(ref _quantity, 1, nameof(Quantity));
                else if (!value && _quantity > 0)
                    SetProperty(ref _quantity, 0, nameof(Quantity));
            }
        }
    }

    // Vrai quand plus d'une langue est suivie (Settings → Languages) : le compteur simple +/- est
    // remplacé par le select par langue (LanguageRows) dans la vue. Figé à la construction de la
    // carte — un changement de réglage ne prend effet qu'au prochain chargement du set
    // (MainViewModel force un rechargement du set ouvert quand les langues suivies changent).
    public bool IsMultiLanguageMode { get; }
    public ObservableCollection<LanguageRowViewModel> LanguageRows { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChevronGlyph))]
    private bool _selectOpen;

    // Petit chevron sur le bouton du select, pour indiquer qu'il est cliquable/dépliable.
    public string ChevronGlyph => SelectOpen ? "▲" : "▼";

    // Appelé (par MainViewModel) chaque fois qu'une ligne de langue change, pour persister le
    // détail par langue — indépendant de la persistance de l'agrégat Quantity (déjà gérée via le
    // PropertyChanged existant sur Quantity, inchangée).
    public Func<CardViewModel, Task>? OnLanguageBreakdownChanged { get; set; }

    public string TriggerLabel
    {
        get
        {
            if (Quantity == 0) return "Not owned";
            var checkedRows = LanguageRows.Where(r => r.Checked).ToList();
            if (checkedRows.Count <= 3)
                return string.Join(", ", checkedRows.Select(r => $"{r.Code} ×{r.Quantity}"));
            return $"{checkedRows.Count} languages · {Quantity} total";
        }
    }

    public string TotalLabel => $"Total: {Quantity} {(Quantity == 1 ? "copy" : "copies")}";

    [RelayCommand] private void ToggleSelect() => SelectOpen = !SelectOpen;
    [RelayCommand] private void CloseSelect() => SelectOpen = false;

    private void OnLanguageRowChanged()
    {
        Quantity = LanguageRows.Sum(r => r.Quantity);
        if (OnLanguageBreakdownChanged is not null)
            _ = OnLanguageBreakdownChanged(this);
    }

    public CardViewModel(
        string cardId, string name, string number, string setId,
        string imageUrl, string? imageLargeUrl, string? rarity, int quantity, bool isWanted, bool isExcluded,
        ImageCacheService imageCache, string? supertype = null, string? subtypes = null,
        IReadOnlyList<string>? trackedLanguages = null, Dictionary<string, int>? languageQuantities = null,
        bool isHolo = false, bool isJapanese = false, bool supportsFirstEdition = false, bool is1stEdition = false)
    {
        CardId = cardId;
        Name = name;
        Number = number;
        SetId = setId;
        ImageUrl = imageUrl;
        ImageLargeUrl = imageLargeUrl;
        Rarity = rarity;
        Supertype = supertype;
        Subtypes = subtypes;
        _quantity = quantity;
        _isOwned = quantity > 0;
        _isWanted = isWanted;
        _isExcluded = isExcluded;
        _isHolo = isHolo;
        _is1stEdition = is1stEdition;
        SupportsFirstEdition = supportsFirstEdition;
        _imageCache = imageCache;
        IsJapanese = isJapanese;

        IsMultiLanguageMode = trackedLanguages is { Count: > 1 };
        if (IsMultiLanguageMode)
        {
            foreach (var code in trackedLanguages!)
            {
                var qty = languageQuantities?.GetValueOrDefault(code) ?? 0;
                LanguageRows.Add(new LanguageRowViewModel(code, LanguageCatalog.Label(code), qty, OnLanguageRowChanged));
            }
        }
    }

    [RelayCommand]
    private void ShowZoom()
    {
        // Beaucoup de sets (notamment le catalogue japonais) n'ont pas de distinction small/large —
        // ImageLargeUrl est alors null et le "_hires.png" deviné ci-dessous n'existe pas (convention
        // propre à pokemontcg.io). CardZoomWindow retente avec ImageUrl (fallbackUrl) si le premier
        // essai échoue, pour afficher l'image disponible en grand plutôt que de rester bloqué.
        var url = ImageLargeUrl
            ?? (ImageUrl.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                ? ImageUrl[..^4] + "_hires.png"
                : ImageUrl);
        Views.CardZoomWindow.ShowFor(Name, Number, Rarity, url, ImageUrl, ImageCacheKey, _imageCache);
    }

    [RelayCommand]
    private void ToggleOwned() => IsOwned = !IsOwned;

    [RelayCommand]
    private void ToggleWanted() => IsWanted = !IsWanted;

    [RelayCommand]
    private void ToggleExcluded() => IsExcluded = !IsExcluded;

    [RelayCommand]
    private void Increment() => Quantity++;

    [RelayCommand]
    private void Decrement() => Quantity--;

    // Les cartes venant de TCGdex/Cardex API n'ont pas d'URL directe (elles viennent du service de
    // redirection de pokemontcg.io, qui ne connaît pas ces cartes) : on retombe sur une recherche
    // par nom plutôt que de ne rien faire au clic.
    // Nom + identifiant du set + numéro (ex: "Lunatone MEP 4") pour cibler la bonne impression.
    // Exception : les sets "Trainer Kit" demi-deck partagent un code marketplace avec un suffixe
    // a/b sur le numéro plutôt que sur le set (voir SetShortCodes.MarketplaceOverrides) — sans ça,
    // "Bagon TK1A 1" ne donne aucun résultat sur Cardmarket alors que "Bagon TK1 1A" si.
    private string CmSearchQuery => Uri.EscapeDataString(
        SetShortCodes.CardmarketCustomOverrides.TryGetValue(SetId, out var cmCustom)
            ? (cmCustom.Code is null
                ? $"{Name} {StripNumberPrefix(Number, cmCustom.StripNumberPrefix)}"
                : $"{Name} {cmCustom.Code} {StripNumberPrefix(Number, cmCustom.StripNumberPrefix)}")
            : SetShortCodes.MarketplaceOverrides.TryGetValue(SetId, out var cmOverride)
                ? $"{Name} {cmOverride.Code} {Number}{cmOverride.Suffix}"
                : SetShortCodes.TrainerKitLetterOverrides.TryGetValue(SetId, out var cmLetterOverride)
                    ? $"{Name} {cmLetterOverride.Code} {SetShortCodes.FormatTrainerKitNumber(Number, cmLetterOverride.PokemonLetter, cmLetterOverride.Position)}"
                    : SetShortCodes.CardmarketUsesShortCodeFrom.Contains(SetId)
                        ? $"{Name} {ShortCode ?? SetId.ToUpperInvariant()} {Number}"
                        : $"{Name} {SetId.ToUpperInvariant()} {Number}");

    private static string StripNumberPrefix(string number, string? prefix) =>
        prefix is not null && number.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? number[prefix.Length..]
            : number;

    // ShortCode + nom + numéro sur 3 chiffres (ex: "SVP Lunatone 004") — pas de ShortCode pour
    // certains sets de secours (TCGdex), on retombe alors sur le SetId en majuscules.
    private static string PadCardNumber(string number) =>
        int.TryParse(number, out var n) ? n.ToString("D3") : number;

    private string TcgSearchQuery => Uri.EscapeDataString(
        SetShortCodes.MarketplaceOverrides.TryGetValue(SetId, out var tcgOverride)
            ? $"{tcgOverride.Code} {Name} {Number}{tcgOverride.Suffix}"
            : SetShortCodes.TrainerKitLetterOverrides.TryGetValue(SetId, out var tcgLetterOverride)
                ? $"{tcgLetterOverride.Code} {Name} {SetShortCodes.FormatTrainerKitNumber(Number, tcgLetterOverride.PokemonLetter, tcgLetterOverride.Position)}"
                : $"{ShortCode ?? SetId.ToUpperInvariant()} {Name} {PadCardNumber(Number)}");

    [RelayCommand]
    private void OpenCmLink()
    {
        var url = !string.IsNullOrEmpty(CmUrl)
            ? CmUrl
            : $"https://www.cardmarket.com/en/Pokemon/Products/Search?searchString={CmSearchQuery}";
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
    }

    [RelayCommand]
    private void OpenTcgLink()
    {
        var url = !string.IsNullOrEmpty(TcgUrl)
            ? TcgUrl
            : $"https://www.tcgplayer.com/search/pokemon/product?productLineName=pokemon&view=grid&q={TcgSearchQuery}";
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
    }

    public async Task LoadImageAsync()
    {
        if (CardImage is not null || IsLoadingImage) return;
        IsLoadingImage = true;
        try
        {
            CardImage = await _imageCache.GetImageAsync(ImageUrl, ImageCacheKey);
        }
        finally
        {
            IsLoadingImage = false;
        }
    }
}
