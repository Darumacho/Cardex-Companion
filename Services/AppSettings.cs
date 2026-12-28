using System.IO;
using System.Text.Json;

namespace Cardex.Services;

public class AppSettings
{
    public string? ApiKey { get; set; }
    public string CollectionBorderColor { get; set; } = "#3a7fc1";
    public bool ShowMyCollection { get; set; } = true;
    public bool ShowStats { get; set; } = true;
    public bool StatsTeamMode { get; set; } = false;
    // Inverse du défaut mobile (voir CardexMobile AppSettings.ShowSetIconInSearch) : desktop
    // montre l'icône par défaut dans la sidebar, cocher cette option bascule sur l'artwork.
    public bool ShowSetArtworkInSearch { get; set; } = false;
    public bool ShowLegalityCheck { get; set; } = true;
    // Catalogue japonais (voir project_japanese_sets) : par défaut, les noms de sets/cartes affichés
    // sont la traduction anglaise fournie par l'API Cardex (NameEn) quand elle existe — cette option
    // force l'affichage du nom natif japonais à la place, même quand une traduction est disponible.
    public bool ShowJapaneseNativeNames { get; set; } = false;
    // Protège FixJpOwnershipContaminationAsync (App.xaml.cs) : certaines cartes JP ont été possédées
    // via OwnedCards (EN) au lieu de OwnedJpCards par le passé (voir incident 2026-12-26) — migré
    // une fois pour toutes par installation plutôt qu'à chaque démarrage.
    public bool JpOwnershipMigrated { get; set; } = false;
    // Pokédex, section "Game Sprites" (voir PokedexWindow.xaml) : si activé, joue le GIF animé
    // quand il existe pour la génération affichée (II-V seulement) au lieu du sprite statique.
    public bool PokedexAnimatedSprites { get; set; } = false;
    public string AchievementSound { get; set; } = "xbox";
    public bool HomeFavoritesExpanded    { get; set; } = true;
    public bool HomeMyCollectionExpanded { get; set; } = true;
    public bool HomeDuplicatesExpanded   { get; set; } = true;
    public bool HomeWantedExpanded       { get; set; } = true;
    public bool HomeStatsExpanded        { get; set; } = false;
    public bool ApiAnnouncementDismissed { get; set; } = false;
    public DateTime? LastCardexSyncAt { get; set; }

    // Clé API Cardex fournie par l'utilisateur pour la synchro de collection (distincte de la clé
    // catalogue intégrée au build, voir CardexApiService) — bookkeeping purement local, jamais
    // envoyé dans le JSON synchronisé.
    public string? CollectionSyncApiKey { get; set; }
    public DateTime? LastCollectionSyncAt { get; set; }
    public string? LastCollectionSyncOrigin { get; set; }

    // Langues suivies pour le décompte de collection (voir LanguageCatalog). Anglais toujours
    // présent par défaut ; au-delà d'une langue, le compteur d'exemplaires d'une carte devient un
    // select par langue plutôt qu'un simple +/-.
    public List<string> TrackedLanguages { get; set; } = new() { "EN" };

    private static readonly JsonSerializerOptions _json = new() { WriteIndented = true };

    private static string FilePath => Path.Combine(AppPaths.DataFolder, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), _json) ?? new();
        }
        catch { }
        return new();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, _json));
        }
        catch { }
    }
}
