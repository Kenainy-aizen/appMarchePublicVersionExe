using System.Globalization;
using Avalonia.Data.Converters;

namespace SIGMPOffline.Desktop.Converters;

/// <summary>
/// Convertit les valeurs numériques nullables échangées avec un <c>NumericUpDown</c>.
/// Par défaut, une valeur absente (<c>null</c>) est remplacée par zéro (champs facultatifs).
/// Lorsque le paramètre vaut <see cref="ParametreObligatoire"/>, <c>null</c> est conservé
/// afin que la validation du formulaire puisse refuser un champ obligatoire vide.
/// </summary>
public sealed class NombreNullableConverter : IValueConverter
{
    /// <summary>Paramètre XAML indiquant que la valeur vide doit être conservée.</summary>
    public const string ParametreObligatoire = "Obligatoire";

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Convertir(value, targetType, EstObligatoire(parameter), culture);

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Convertir(value, targetType, EstObligatoire(parameter), culture);

    private static bool EstObligatoire(object? parameter)
        => parameter is string texte
            && string.Equals(texte, ParametreObligatoire, StringComparison.OrdinalIgnoreCase);

    private static object? Convertir(object? value, Type targetType, bool conserverNull, CultureInfo culture)
    {
        var type = Nullable.GetUnderlyingType(targetType) ?? targetType;

        if (value is null || value is DBNull)
        {
            if (conserverNull)
            {
                return null;
            }

            if (type == typeof(int))
            {
                return 0;
            }

            if (type == typeof(long))
            {
                return 0L;
            }

            if (type == typeof(double))
            {
                return 0d;
            }

            if (type == typeof(float))
            {
                return 0f;
            }

            return 0m;
        }

        if (type == typeof(decimal))
        {
            return value is decimal decimalValeur
                ? decimalValeur
                : System.Convert.ToDecimal(value, culture);
        }

        if (type == typeof(int))
        {
            return value is int intValeur
                ? intValeur
                : System.Convert.ToInt32(value, culture);
        }

        if (type == typeof(long))
        {
            return value is long longValeur
                ? longValeur
                : System.Convert.ToInt64(value, culture);
        }

        if (type == typeof(double))
        {
            return value is double doubleValeur
                ? doubleValeur
                : System.Convert.ToDouble(value, culture);
        }

        if (type == typeof(float))
        {
            return value is float floatValeur
                ? floatValeur
                : System.Convert.ToSingle(value, culture);
        }

        return value;
    }
}
