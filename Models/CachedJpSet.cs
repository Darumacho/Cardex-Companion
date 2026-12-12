using System.ComponentModel.DataAnnotations;

namespace Cardex.Models;

// Catalogue japonais (étape 1 : consultation seule, pas de suivi de possession — voir
// [[project_japanese_sets]]). Même rôle que CachedSet, mais schéma plus pauvre côté API
// (api.cardex-api.dev/api/jp/sets) : pas de PtcgoCode/ShortCode/Source, LogoUrl/SymbolUrl vides
// pour l'instant (assets pas encore prêts côté API au 2026-12-08).
public class CachedJpSet
{
    [Key] public string SetId { get; set; } = "";
    public string Name { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string Series { get; set; } = "";

    // Nom anglais si disponible (7 des 130 sets JP n'en ont pas encore, voir project_japanese_sets),
    // sinon repli sur le nom natif.
    public string DisplayName => string.IsNullOrEmpty(NameEn) ? Name : NameEn;
    public int Total { get; set; }
    public string ReleaseDate { get; set; } = "";
    public string LogoUrl { get; set; } = "";
    public string SymbolUrl { get; set; } = "";
    public DateTime CachedAt { get; set; }
    public bool StandardLegal { get; set; }
    public bool ExpandedLegal { get; set; }
}
