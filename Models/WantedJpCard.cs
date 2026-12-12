using System.ComponentModel.DataAnnotations;

namespace Cardex.Models;

// Pendant de WantedCard pour le catalogue japonais — voir OwnedJpCard pour la raison d'une table
// séparée plutôt qu'une réutilisation de WantedCards.
public class WantedJpCard
{
    [Key] public string CardId { get; set; } = "";
    public string SetId { get; set; } = "";
}
