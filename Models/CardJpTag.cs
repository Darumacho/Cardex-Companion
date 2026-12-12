using System.ComponentModel.DataAnnotations;

namespace Cardex.Models;

// Pendant de CardTag pour le catalogue japonais — table séparée (voir OwnedJpCard), mais pointe
// vers les mêmes définitions de Tag (Tags est une liste générique, partagée entre les deux
// catalogues : les catégories de l'utilisateur ne sont pas spécifiques à une langue).
public class CardJpTag
{
    [Key]
    public string CardId { get; set; } = "";
    public int    TagId  { get; set; }
}
