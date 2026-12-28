using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cardex.Data;
using Cardex.Models;
using Microsoft.EntityFrameworkCore;

namespace Cardex.Services;

// Référentiel Pokédex (SeedData/pokedex.json, 1025 entrées, généré une fois depuis PokeAPI — voir
// project_cardwatcher) + déverrouillage par possession de carte. Aucune table DB : chargé en
// mémoire au premier accès (petit JSON texte, ~400 Ko), le statut "possédé" est recalculé à chaque
// ouverture de la fenêtre Pokédex à partir de CachedCards/OwnedCards (jamais stocké — pas besoin,
// peu coûteux à requêter et évite un état à tenir synchronisé).
public static class PokedexDataService
{
    private static List<PokedexEntry>? _entries;
    private static Dictionary<string, int>? _nameToNumber;

    public static IReadOnlyList<PokedexEntry> LoadAll()
    {
        if (_entries is not null) return _entries;

        var asm = Assembly.GetExecutingAssembly();
        using var stream = asm.GetManifestResourceStream("Cardex.SeedData.pokedex.json");
        if (stream is null) { _entries = []; return _entries; }

        using var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true);
        var json = reader.ReadToEnd();
        _entries = JsonSerializer.Deserialize<List<PokedexEntry>>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];

        _nameToNumber = _entries.ToDictionary(e => NormalizeKey(e.Name), e => e.Number);
        return _entries;
    }

    // Numéro -> nombre total de cartes possédées de cette espèce (toutes cartes Pokémon possédées,
    // Quantity > 0, dont le nom une fois "nettoyé" des mécaniques de jeu — ex/GX/V/Mega/formes
    // régionales/préfixe de dresseur... — correspond à cette espèce du Pokédex ; Quantity sommée
    // sur toutes les cartes/sets différents portant ce nom). Un numéro est "débloqué" (possédé) s'il
    // est présent dans ce dictionnaire. Best-effort — les noms de cartes Pokémon TCG ont trop de
    // variantes pour un matching exhaustif garanti ; ajuster StripGameplaySuffixesAndPrefixes si des
    // cas manquants sont signalés.
    public static async Task<Dictionary<int, int>> GetOwnedCountsAsync(AppDbContext db)
    {
        LoadAll();
        var nameToNumber = _nameToNumber!;

        var ownedCards = await db.OwnedCards
            .Where(o => o.Quantity > 0)
            .Join(db.CachedCards, o => o.CardId, c => c.CardId, (o, c) => new { c.Name, c.Supertype, o.Quantity })
            .Where(x => x.Supertype == "Pokémon" || x.Supertype == null)
            .Select(x => new { x.Name, x.Quantity })
            .ToListAsync();

        var counts = new Dictionary<int, int>();
        foreach (var card in ownedCards)
        {
            foreach (var candidate in CandidateSpeciesNames(card.Name))
            {
                if (nameToNumber.TryGetValue(NormalizeKey(candidate), out var number))
                    counts[number] = counts.GetValueOrDefault(number) + card.Quantity;
            }
        }
        return counts;
    }

    // "Pikachu & Zekrom-GX" -> débloque les deux ; sinon juste le nom lui-même.
    private static IEnumerable<string> CandidateSpeciesNames(string cardName) =>
        cardName.Split(" & ", StringSplitOptions.TrimEntries).Select(StripGameplaySuffixesAndPrefixes);

    private static readonly Regex TrainerPossessivePrefix = new(@"^[A-Za-z][A-Za-z]*['’]s\s+", RegexOptions.Compiled);

    private static readonly string[] Prefixes =
    [
        "Mega ", "Shining ", "Radiant ", "Ancient ", "Primal ", "Origin Forme ",
        "Alolan ", "Galarian ", "Hisuian ", "Paldean ", "Light ", "Dark ",
    ];

    // Ordre important : les suffixes les plus longs/spécifiques d'abord (ex. "VMAX" avant "V").
    private static readonly string[] Suffixes =
    [
        " Crowned Sword", " Crowned Shield", " VSTAR", " VMAX", " BREAK", " LEGEND", " Prime",
        " GX", "-GX", " EX", "-EX", " ex", " V", " SP", " Lv.X", " Star", " δ", " ☆",
    ];

    private static string StripGameplaySuffixesAndPrefixes(string name)
    {
        name = name.Trim();
        name = TrainerPossessivePrefix.Replace(name, "");

        foreach (var prefix in Prefixes)
            if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                name = name[prefix.Length..];

        foreach (var suffix in Suffixes)
            if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                name = name[..^suffix.Length];

        return name.Trim();
    }

    private static string NormalizeKey(string name) =>
        name.Trim().ToLowerInvariant().Replace(".", "").Replace("'", "").Replace("’", "").Replace(" ", "");
}
