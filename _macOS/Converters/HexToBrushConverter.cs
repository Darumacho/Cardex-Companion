using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Cardex.Converters;

// "#FF5959" -> brosse (couleurs des barres de stats du Pokédex, PokedexStatRow.ColorHex). WPF
// convertit seul une string en Brush dans une liaison ; Avalonia ne le garantit pas.
public class HexToBrushConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is string s && Color.TryParse(s, out var c) ? new SolidColorBrush(c) : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
