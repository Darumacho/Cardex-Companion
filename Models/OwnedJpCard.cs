using System.ComponentModel.DataAnnotations;

namespace Cardex.Models;

// Pendant de OwnedCard pour le catalogue japonais — table séparée plutôt qu'une réutilisation de
// OwnedCards (voir [[project_japanese_sets]]) : les SetId JP peuvent être identiques à des SetId EN
// (ex. "neo1"), mieux vaut ne jamais dépendre de l'unicité des CardId entre les deux catalogues.
public class OwnedJpCard
{
    [Key]
    public string CardId { get; set; } = "";
    public string SetId { get; set; } = "";
    public int Quantity { get; set; } = 1;
    public bool IsHolo { get; set; } = false;
    public bool Is1stEdition { get; set; } = false;
    public DateTime OwnedAt { get; set; } = DateTime.UtcNow;
}
