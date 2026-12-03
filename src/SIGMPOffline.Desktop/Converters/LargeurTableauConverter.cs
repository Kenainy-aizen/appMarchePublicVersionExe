using System.Globalization;
using Avalonia.Data.Converters;

namespace SIGMPOffline.Desktop.Converters;

/// <summary>
/// Calcule la largeur d'un tableau à partir de la largeur disponible de son
/// conteneur, en garantissant une largeur minimale lisible. Au-dessus du seuil,
/// le tableau occupe toute la largeur de la carte ; en dessous, il conserve sa
/// largeur minimale et le conteneur de défilement prend le relais.
/// </summary>
public sealed class LargeurTableauConverter : IValueConverter
{
    /// <summary>Instance partagée, utilisée comme ressource XAML.</summary>
    public static readonly LargeurTableauConverter Instance = new();

    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var disponible = value is double largeur && double.IsFinite(largeur) && largeur > 0
            ? largeur
            : 0d;

        var minimale = 0d;
        if (parameter is string texte)
        {
            double.TryParse(texte, NumberStyles.Float, CultureInfo.InvariantCulture, out minimale);
        }

        return Math.Max(disponible, minimale);
    }

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
