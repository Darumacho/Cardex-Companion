using System.Globalization;
using System.Windows.Data;

namespace Cardex.Converters;

// Compare deux valeurs liées (ex. l'onglet de génération survolé vs celui actuellement sélectionné,
// voir PokedexWindow.xaml) : true si égales, pour piloter un DataTrigger de surbrillance.
public class EqualsMultiConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        => values.Length == 2 && Equals(values[0], values[1]);

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
