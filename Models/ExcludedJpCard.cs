using System.ComponentModel.DataAnnotations;

namespace Cardex.Models;

// Pendant de ExcludedCard pour le catalogue japonais — voir OwnedJpCard pour la raison d'une table
// séparée plutôt qu'une réutilisation de ExcludedCards.
public class ExcludedJpCard
{
    [Key] public string CardId { get; set; } = "";
    public string SetId { get; set; } = "";
}
