namespace Cardex.Models;

// Référentiel statique (Pokédex national complet, généré une fois depuis PokeAPI — voir
// SeedData/pokedex.json et project_cardwatcher) : jamais stocké en base, chargé en mémoire au
// premier accès par PokedexDataService. Le sprite (petit, 96x96) est embarqué
// (Assets/PokedexSprites/{Number}.png) ; ArtworkUrl (grande illustration officielle) est chargée à
// la demande via ImageCacheService, comme les images de carte.
public record PokedexEntry(
    int Number,
    string Name,
    string Genus,
    List<PokedexFlavorText> Descriptions,
    List<string> Types,
    int HeightDm,
    int WeightHg,
    string? ArtworkUrl,
    int Hp,
    int Attack,
    int Defense,
    int SpAttack,
    int SpDefense,
    int Speed,
    List<PokedexAbility> Abilities,
    List<PokedexForm> Forms,
    PokedexEvolutionNode? EvolutionChain,
    List<PokedexGenSprites> GenerationSprites);

public record PokedexAbility(string Name, bool IsHidden);

// Sprites de jeu par génération (façon Bulbapedia : face/dos, normal et shiny) — voir
// enrich_gen_sprites.py. Pour les générations I-VII, Front/Back/FrontShiny/BackShiny sont des URLs
// distantes (PNG/GIF, chargées directement par Image). Pour VIII/IX, les sprites sources sont en
// WebP (non décodable nativement par WPF) : ils ont été convertis en PNG et embarqués localement
// (Assets/PokedexGenSprites/{Number}/...), d'où des chemins pack "/Assets/..." à la place d'URLs —
// la liaison XAML est identique dans les deux cas (Image.Source accepte les deux formes de chaîne).
// Un champ peut être null si ce sprite précis n'existe pas pour cette espèce/génération (ex. pas de
// version shiny en génération I).
// AnimatedFront/Back/FrontShiny/BackShiny (GIF) n'existent que pour les générations II-V (voir
// enrich_animated_sprites.py, même jeu que Front/Back pour rester cohérent) — null sinon. Affichés
// à la place du sprite statique uniquement si AppSettings.PokedexAnimatedSprites est activé (voir
// GifImageBehavior, PokedexWindow.xaml).
public record PokedexGenSprites(
    string Generation, string? Front, string? Back, string? FrontShiny, string? BackShiny,
    string? AnimatedFront, string? AnimatedBack, string? AnimatedFrontShiny, string? AnimatedBackShiny)
{
    public bool HasFront => !string.IsNullOrEmpty(Front);
    public bool HasBack => !string.IsNullOrEmpty(Back);
    public bool HasFrontShiny => !string.IsNullOrEmpty(FrontShiny);
    public bool HasBackShiny => !string.IsNullOrEmpty(BackShiny);
}

// Texte du Pokédex pour une génération de jeux donnée (ex. "I" -> texte Rouge/Bleu/Jaune) — voir
// enrich_descriptions.py, un seul texte retenu par génération même si plusieurs jeux la composent.
public record PokedexFlavorText(string Generation, string Text);

// Forme alternative (Méga, régionale, Gigamax...) : Number est un id PokeAPI (pas un vrai numéro de
// Pokédex national, ex. 10034 pour Méga Charizard X), Name est best-effort (voir format_variety_name
// dans le script de génération, pas garanti parfait pour toutes les formes exotiques). Types/Stats/
// Abilities sont propres à la forme (une Méga-évolution change souvent de type et de stats par
// rapport à l'espèce de base) — enrichis via un second passage PokeAPI (voir enrich_forms.py),
// affichés dans leur propre sous-fenêtre (PokedexFormWindow).
public record PokedexForm(
    int Number,
    string Name,
    List<string> Types,
    int HeightDm,
    int WeightHg,
    int Hp,
    int Attack,
    int Defense,
    int SpAttack,
    int SpDefense,
    int Speed,
    List<PokedexAbility> Abilities,
    string? Description)
{
    public bool HasDescription => !string.IsNullOrEmpty(Description);
    public string ArtworkUrl => $"https://raw.githubusercontent.com/PokeAPI/sprites/master/sprites/pokemon/other/official-artwork/{Number}.png";
    public string SpriteUrl => $"https://raw.githubusercontent.com/PokeAPI/sprites/master/sprites/pokemon/{Number}.png";
}

// Nœud d'une chaîne d'évolution (arbre, pour supporter les ramifications comme Évoli). Condition
// est nulle pour la racine (le Pokémon lui-même), sinon une courte description de comment ce nœud
// évolue depuis son parent (ex. "Level 16", "Use Water Stone").
public record PokedexEvolutionNode(int Number, string Name, string? Condition, List<PokedexEvolutionNode> Children)
{
    // Binding direct (pas de StringFormat : ignoré par WPF quand la propriété cible n'est pas un
    // string, ce qui laissait l'Image vide dans PokedexWindow.xaml).
    public string SpritePath => $"/Assets/PokedexSprites/{Number}.png";
}
