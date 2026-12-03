using System.Globalization;
using Avalonia.Data.Converters;

namespace SIGMPOffline.Desktop.Converters;

/// <summary>
/// Indique si une valeur d'énumération fait partie de la liste de noms passée en
/// paramètre (séparés par des virgules). Sert à appliquer une classe visuelle
/// sémantique sans dupliquer la logique dans les vues.
/// </summary>
public sealed class EnumDansConverter : IValueConverter
{
    /// <summary>Instance partagée, utilisée comme ressource XAML.</summary>
    public static readonly EnumDansConverter Instance = new();

    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not Enum enumeration || parameter is not string noms)
        {
            return false;
        }

        return noms
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(nom => string.Equals(nom, enumeration.ToString(), StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
