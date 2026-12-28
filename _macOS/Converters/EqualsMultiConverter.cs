using System.Globalization;
using Avalonia.Data.Converters;

namespace Cardex.Converters;

// Portage de Converters/EqualsMultiConverter.cs (WPF) : true si les deux valeurs liées sont égales
// (onglet de génération vs celui sélectionné, voir PokedexWindow.axaml).
public class EqualsMultiConverter : IMultiValueConverter
{
    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        => values.Count == 2 && Equals(values[0], values[1]);
}
