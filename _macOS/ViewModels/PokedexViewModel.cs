using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Cardex.Data;
using Cardex.Models;
using Cardex.Services;
using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;

namespace Cardex.ViewModels;

// Portage de ViewModels/PokedexViewModel.cs (WPF) : Bitmap Avalonia au lieu de BitmapImage,
// WindowState Avalonia. Les chemins "/Assets/..." sont résolus par Platform/PokedexImage.

// Une case à cocher du menu de filtre multi-sélection (Type/Génération, voir PokedexWindow.xaml).
public partial class FilterOption(string name) : ObservableObject
{
    public string Name { get; } = name;
    [ObservableProperty] private bool _isSelected;
}

// Une ligne du tableau de stats façon Bulbapedia : valeur de base + plage min/max au niveau 100
// (IV 0/nature neutre vs IV 31/EV 252/nature favorable) + largeur de barre proportionnelle
// (plafonnée à 255, le max théorique d'une stat de base).
public record PokedexStatRow(string Label, int Value, int Min100, int Max100, double BarWidth, string ColorHex, bool IsTotal)
{
    public bool ShowBar => !IsTotal;
}

// Logique partagée entre PokedexEntryViewModel (espèce) et PokedexFormViewModel (forme alternative,
// voir PokedexFormWindow) : les deux affichent le même tableau de stats et les mêmes icônes de type.
public static class PokedexStatsHelper
{
    private const double BarMaxWidth = 180.0;
    private const int StatCap = 255;

    // Plafond Shedinja (HP de base 1 -> toujours 1 PV en jeu, peu importe la formule) : seul écart
    // connu à la formule générique, les autres stats de base suivent la formule standard.
    public static IReadOnlyList<PokedexStatRow> BuildStatRows(int hp, int attack, int defense, int spAttack, int spDefense, int speed)
    {
        var rows = new List<PokedexStatRow>
        {
            BuildRow("HP", hp, isHp: true, "#FF5959"),
            BuildRow("Attack", attack, isHp: false, "#F5AC78"),
            BuildRow("Defense", defense, isHp: false, "#FAE078"),
            BuildRow("Sp. Atk", spAttack, isHp: false, "#9DB7F5"),
            BuildRow("Sp. Def", spDefense, isHp: false, "#A7DB8D"),
            BuildRow("Speed", speed, isHp: false, "#FA92B2"),
        };
        var total = hp + attack + defense + spAttack + spDefense + speed;
        rows.Add(new PokedexStatRow("Total", total, 0, 0, 0, "#8C8C8C", IsTotal: true));
        return rows;
    }

    private static PokedexStatRow BuildRow(string label, int baseStat, bool isHp, string color)
    {
        var (min, max) = isHp
            ? (2 * baseStat + 110, 2 * baseStat + 204)
            : ((int)Math.Floor((2 * baseStat + 5) * 0.9), (int)Math.Floor((2 * baseStat + 99) * 1.1));
        var width = Math.Min(1.0, baseStat / (double)StatCap) * BarMaxWidth;
        return new PokedexStatRow(label, baseStat, min, max, width, color, IsTotal: false);
    }

    // Icônes de type (Assets/Types/{Nom}.png) — les types PokeAPI sont en minuscules ("poison"),
    // les fichiers d'assets sont capitalisés ("Poison.png").
    public static IReadOnlyList<string> BuildTypeIconPaths(IEnumerable<string> types) =>
        types.Select(t => $"/Assets/Types/{char.ToUpperInvariant(t[0])}{t[1..]}.png").ToList();
}

// Enveloppe d'affichage pour un onglet "Game Sprites" (voir PokedexEntryViewModel.GenerationSpriteTabs)
// — ajoute le libellé (et le signalement "(unofficial)") sans modifier le record PokedexGenSprites brut
// issu de pokedex.json, et expose les mêmes pass-through que lui pour rester bindable à l'identique
// dans PokedexWindow.xaml (GifImageBehavior, UniformGrid, etc.).
public record PokedexGenSpriteTab(PokedexGenSprites Sprites, bool IsUnofficial)
{
    public string Generation => Sprites.Generation;
    // Certains Pokémon de génération VI+ ont un sprite "Gen V" renseigné par PokeAPI alors qu'ils
    // n'ont jamais existé dans les jeux Noir/Blanc : extension fan-made du style Gen V reprise par le
    // dépôt de sprites communautaire, pas un vrai sprite de jeu — signalé ici pour éviter toute
    // confusion (retour utilisateur du 2026-12-28).
    public string Label => IsUnofficial ? $"{Sprites.Generation} (unofficial)" : Sprites.Generation;
    public string? Front => Sprites.Front;
    public string? Back => Sprites.Back;
    public string? FrontShiny => Sprites.FrontShiny;
    public string? BackShiny => Sprites.BackShiny;
    public string? AnimatedFront => Sprites.AnimatedFront;
    public string? AnimatedBack => Sprites.AnimatedBack;
    public string? AnimatedFrontShiny => Sprites.AnimatedFrontShiny;
    public string? AnimatedBackShiny => Sprites.AnimatedBackShiny;
    public bool HasFront => Sprites.HasFront;
    public bool HasBack => Sprites.HasBack;
    public bool HasFrontShiny => Sprites.HasFrontShiny;
    public bool HasBackShiny => Sprites.HasBackShiny;
}

public partial class PokedexEntryViewModel(PokedexEntry entry, int ownedCount) : ObservableObject
{
    public PokedexEntry Entry { get; } = entry;
    public int Number => Entry.Number;
    public string Name => IsOwned ? Entry.Name : "???";
    public string DisplayNumber => $"#{Entry.Number:000}";
    public int OwnedCount { get; } = ownedCount;
    public bool IsOwned => OwnedCount > 0;
    public bool IsUnowned => !IsOwned;
    public string OwnedCountText => OwnedCount == 1 ? "You own 1 card of this Pokémon" : $"You own {OwnedCount} cards of this Pokémon";
    // Pack URI vers le sprite embarqué (voir Assets/PokedexSprites/{Number}.png, Cardex.csproj) —
    // seulement affiché si possédé, sinon un simple "?" le remplace (voir PokedexWindow.xaml).
    public string SpritePath => $"/Assets/PokedexSprites/{Entry.Number}.png";
    public IReadOnlyList<string> TypeIconPaths => PokedexStatsHelper.BuildTypeIconPaths(Entry.Types);

    public bool HasForms => Entry.Forms.Count > 0;
    public bool HasEvolutionChain => Entry.EvolutionChain is not null
        && (Entry.EvolutionChain.Children.Count > 0 || Entry.EvolutionChain.Number != Number);
    public bool HasGenerationSprites => Entry.GenerationSprites.Count > 0;
    public bool ShowEvolutionSection => IsOwned && HasEvolutionChain;
    public bool ShowFormsSection => IsOwned && HasForms;
    public bool ShowGenSpritesSection => IsOwned && HasGenerationSprites;

    public IReadOnlyList<PokedexGenSpriteTab> GenerationSpriteTabs { get; } = entry.GenerationSprites
        .Select(g => new PokedexGenSpriteTab(g,
            PokedexViewModel.GenerationRanges.TryGetValue(g.Generation, out var range) && entry.Number > range.Max))
        .ToList();

    public IReadOnlyList<PokedexStatRow> StatRows =>
        PokedexStatsHelper.BuildStatRows(Entry.Hp, Entry.Attack, Entry.Defense, Entry.SpAttack, Entry.SpDefense, Entry.Speed);

    // Onglet de génération actif dans le cadre "Description" (voir PokedexWindow.xaml) — démarre sur
    // la première génération disponible (la plus ancienne apparition de l'espèce) et reste mémorisé
    // tant que la fenêtre Pokédex est ouverte, même si on navigue vers une autre espèce puis revient.
    [ObservableProperty]
    private PokedexFlavorText? _selectedDescription = entry.Descriptions.Count > 0 ? entry.Descriptions[0] : null;

    [RelayCommand]
    private void SelectDescription(PokedexFlavorText description) => SelectedDescription = description;

    // Même principe que SelectedDescription, pour le cadre "Game Sprites" façon Bulbapedia (face/dos,
    // normal/shiny, un onglet par génération où l'espèce a une représentation sprite connue).
    [ObservableProperty]
    private PokedexGenSpriteTab? _selectedGenSprites = entry.GenerationSprites.Count > 0
        ? new PokedexGenSpriteTab(entry.GenerationSprites[0],
            PokedexViewModel.GenerationRanges.TryGetValue(entry.GenerationSprites[0].Generation, out var firstGenRange) && entry.Number > firstGenRange.Max)
        : null;

    [RelayCommand]
    private void SelectGenSprites(PokedexGenSpriteTab sprites) => SelectedGenSprites = sprites;
}

// Détail d'une forme alternative (Méga/régionale/Gigamax...), affiché dans sa propre sous-fenêtre
// (PokedexFormWindow) ouverte depuis le volet de détail de l'espèce de base. Contrairement à
// PokedexEntryViewModel, pas de notion de possession (les formes ne sont pas suivies individuellement
// dans la collection) ni d'évolution/formes imbriquées — juste les stats/types/abilities propres à
// cette forme.
public partial class PokedexFormViewModel : ObservableObject
{
    private readonly ImageCacheService _imageCache;

    public PokedexForm Form { get; }
    public string Name => Form.Name;
    public string DisplayNumber => $"#{Form.Number}";
    public IReadOnlyList<string> TypeIconPaths => PokedexStatsHelper.BuildTypeIconPaths(Form.Types);
    public IReadOnlyList<PokedexStatRow> StatRows =>
        PokedexStatsHelper.BuildStatRows(Form.Hp, Form.Attack, Form.Defense, Form.SpAttack, Form.SpDefense, Form.Speed);
    public string HeightText => $"{Form.HeightDm / 10.0:0.0} m";
    public string WeightText => $"{Form.WeightHg / 10.0:0.0} kg";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasArtwork))]
    [NotifyPropertyChangedFor(nameof(ShowPlaceholder))]
    private Bitmap? _artwork;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPlaceholder))]
    private bool _isLoading;

    public bool HasArtwork => Artwork is not null;
    public bool ShowPlaceholder => !HasArtwork && !IsLoading;

    public PokedexFormViewModel(PokedexForm form, ImageCacheService imageCache)
    {
        Form = form;
        _imageCache = imageCache;
    }

    public async Task LoadArtworkAsync()
    {
        IsLoading = true;
        try
        {
            Artwork = await _imageCache.GetFullResImageAsync(Form.ArtworkUrl, $"pokedex-form-{Form.Number}");
        }
        finally
        {
            IsLoading = false;
        }
    }
}

// Fenêtre dédiée (voir PokedexWindow.xaml), ouverte depuis le bouton DexIcon de la sidebar
// (MainViewModel.ToggleDexCommand). Grille des 1025 espèces (PokedexDataService.LoadAll) + volet de
// détail qui s'ouvre au clic — IsOwned calculé une fois à l'ouverture depuis la collection
// (PokedexDataService.GetOwnedNumbersAsync), pas de rafraîchissement live si la collection change
// pendant que la fenêtre est ouverte (même convention que CollectionStatsViewModel : recalculé à
// chaque (ré)ouverture, pas abonné aux changements).
public partial class PokedexViewModel : ObservableObject
{
    private readonly AppDbContext _db;
    private readonly ImageCacheService _imageCache;
    private readonly AppSettings _settings;

    public ObservableCollection<PokedexEntryViewModel> Entries { get; } = [];

    [ObservableProperty]
    private bool _animatedSpritesEnabled;

    partial void OnAnimatedSpritesEnabledChanged(bool value)
    {
        _settings.PokedexAnimatedSprites = value;
        _settings.Save();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    [NotifyPropertyChangedFor(nameof(NoSelection))]
    [NotifyPropertyChangedFor(nameof(HeightText))]
    [NotifyPropertyChangedFor(nameof(WeightText))]
    private PokedexEntryViewModel? _selectedEntry;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasArtwork))]
    [NotifyPropertyChangedFor(nameof(ShowUnknownPlaceholder))]
    private Bitmap? _selectedArtwork;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowUnknownPlaceholder))]
    private bool _isLoadingArtwork;

    [ObservableProperty] private int _ownedCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilteredEntries))]
    private string _searchText = "";

    // Ordre classique des 18 types (voir Assets/Types/*.png).
    private static readonly string[] TypeNames =
    [
        "Normal", "Fire", "Water", "Electric", "Grass", "Ice", "Fighting", "Poison",
        "Ground", "Flying", "Psychic", "Bug", "Rock", "Ghost", "Dragon", "Dark", "Steel", "Fairy",
    ];

    // Bornes de numéro national par génération (constantes du jeu, pas dérivées de pokedex.json) —
    // internal : réutilisé par PokedexEntryViewModel.GenerationSpriteTabs pour détecter les sprites
    // "unofficial" (voir plus bas).
    internal static readonly Dictionary<string, (int Min, int Max)> GenerationRanges = new()
    {
        ["I"] = (1, 151), ["II"] = (152, 251), ["III"] = (252, 386), ["IV"] = (387, 493),
        ["V"] = (494, 649), ["VI"] = (650, 721), ["VII"] = (722, 809), ["VIII"] = (810, 905),
        ["IX"] = (906, 1025),
    };

    // Choix multiples (ComboBox natif ne supporte pas la multi-sélection) : chaque option est une
    // case à cocher indépendante (voir FilterOption), le menu reste ouvert tant qu'on coche/décoche
    // (Popup.StaysOpen="False" ferme seulement au clic extérieur, voir PokedexWindow.xaml).
    public ObservableCollection<FilterOption> TypeOptions { get; } = new(TypeNames.Select(t => new FilterOption(t)));
    public ObservableCollection<FilterOption> GenerationOptions { get; } = new(GenerationRanges.Keys.Select(g => new FilterOption(g)));

    public bool AnyTypeSelected => TypeOptions.Any(o => o.IsSelected);
    public bool AnyGenerationSelected => GenerationOptions.Any(o => o.IsSelected);
    public string TypeFilterSummary => AnyTypeSelected
        ? string.Join(", ", TypeOptions.Where(o => o.IsSelected).Select(o => o.Name))
        : "All Types";
    public string GenerationFilterSummary => AnyGenerationSelected
        ? string.Join(", ", GenerationOptions.Where(o => o.IsSelected).Select(o => o.Name))
        : "All Generations";

    private void OnFilterOptionChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(FilteredEntries));
        OnPropertyChanged(nameof(AnyTypeSelected));
        OnPropertyChanged(nameof(AnyGenerationSelected));
        OnPropertyChanged(nameof(TypeFilterSummary));
        OnPropertyChanged(nameof(GenerationFilterSummary));
    }

    public int TotalCount => PokedexDataService.LoadAll().Count;
    public bool HasSelection => SelectedEntry is not null;
    public bool NoSelection => SelectedEntry is null;
    public bool HasArtwork => SelectedArtwork is not null;
    public bool ShowUnknownPlaceholder => HasSelection && !HasArtwork && !IsLoadingArtwork;
    public string HeightText => SelectedEntry is null ? "" : $"{SelectedEntry.Entry.HeightDm / 10.0:0.0} m";
    public string WeightText => SelectedEntry is null ? "" : $"{SelectedEntry.Entry.WeightHg / 10.0:0.0} kg";

    // Recherche par numéro ("#6"/"6") ou par nom (sous-chaîne, insensible à la casse) — ne révèle pas
    // le nom des espèces non possédées : on matche quand même dessus (pour pouvoir les retrouver/
    // cliquer), seul l'affichage ("???") reste masqué, cohérent avec le reste de la fenêtre. Combiné
    // avec les filtres Type et Génération (tous les trois cumulatifs, pas exclusifs entre eux).
    public IEnumerable<PokedexEntryViewModel> FilteredEntries
    {
        get
        {
            IEnumerable<PokedexEntryViewModel> result = Entries;

            var query = SearchText.Trim();
            if (query.Length > 0)
            {
                var numberQuery = query.TrimStart('#');
                result = result.Where(e =>
                    e.Entry.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    e.Number.ToString().Contains(numberQuery));
            }

            if (AnyTypeSelected)
            {
                var selectedTypes = TypeOptions.Where(o => o.IsSelected).Select(o => o.Name.ToLowerInvariant()).ToHashSet();
                result = result.Where(e => e.Entry.Types.Any(selectedTypes.Contains));
            }

            if (AnyGenerationSelected)
            {
                var selectedRanges = GenerationOptions.Where(o => o.IsSelected).Select(o => GenerationRanges[o.Name]).ToList();
                result = result.Where(e => selectedRanges.Any(r => e.Number >= r.Min && e.Number <= r.Max));
            }

            return result;
        }
    }

    public PokedexViewModel(AppDbContext db, ImageCacheService imageCache, AppSettings settings)
    {
        _db = db;
        _imageCache = imageCache;
        _settings = settings;
        _animatedSpritesEnabled = settings.PokedexAnimatedSprites;
        foreach (var option in TypeOptions) option.PropertyChanged += OnFilterOptionChanged;
        foreach (var option in GenerationOptions) option.PropertyChanged += OnFilterOptionChanged;
    }

    public async Task LoadAsync()
    {
        var counts = await PokedexDataService.GetOwnedCountsAsync(_db);
        OwnedCount = counts.Count;

        Entries.Clear();
        foreach (var entry in PokedexDataService.LoadAll())
            Entries.Add(new PokedexEntryViewModel(entry, counts.GetValueOrDefault(entry.Number)));
    }

    [RelayCommand]
    private async Task SelectEntryAsync(PokedexEntryViewModel entry)
    {
        SelectedEntry = entry;
        SelectedArtwork = null;

        if (!entry.IsOwned || string.IsNullOrEmpty(entry.Entry.ArtworkUrl)) return;

        IsLoadingArtwork = true;
        try
        {
            SelectedArtwork = await _imageCache.GetFullResImageAsync(entry.Entry.ArtworkUrl, $"pokedex-{entry.Number}");
        }
        finally
        {
            IsLoadingArtwork = false;
        }
    }

    // Navigation depuis un nœud de la chaîne d'évolution (voir PokedexWindow.xaml) : le nœud ne
    // porte que le numéro, on retrouve l'entrée correspondante déjà chargée dans Entries.
    [RelayCommand]
    private async Task SelectByNumberAsync(int number)
    {
        var target = Entries.FirstOrDefault(e => e.Number == number);
        if (target is not null)
            await SelectEntryAsync(target);
    }

    // Une sous-fenêtre par numéro de forme (Méga/régionale/Gigamax...), mais une seule instance par
    // forme : un second clic sur la même forme ramène au premier plan plutôt que d'en ouvrir une
    // autre (plusieurs formes DIFFÉRENTES peuvent quand même rester ouvertes côte à côte, ex. Méga
    // Charizard X et Y en même temps).
    private readonly Dictionary<int, Views.PokedexFormWindow> _openFormWindows = [];

    [RelayCommand]
    private void OpenForm(PokedexForm form)
    {
        if (_openFormWindows.TryGetValue(form.Number, out var existing))
        {
            if (existing.WindowState == Avalonia.Controls.WindowState.Minimized)
                existing.WindowState = Avalonia.Controls.WindowState.Normal;
            existing.Activate();
            return;
        }

        var vm = new PokedexFormViewModel(form, _imageCache);
        var window = new Views.PokedexFormWindow(vm);
        _openFormWindows[form.Number] = window;
        window.Closed += (_, _) => _openFormWindows.Remove(form.Number);
        window.Show();
        _ = vm.LoadArtworkAsync();
    }
}
