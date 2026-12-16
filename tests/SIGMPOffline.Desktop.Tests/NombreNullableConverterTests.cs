using System.Globalization;
using SIGMPOffline.Desktop.Converters;

namespace SIGMPOffline.Desktop.Tests;

/// <summary>Tests du convertisseur des champs numériques nullables.</summary>
public class NombreNullableConverterTests
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("fr-FR");
    private readonly NombreNullableConverter _convertisseur = new();

    [Fact]
    public void Convert_null_vers_decimal_nullable_retourne_zero()
    {
        var resultat = _convertisseur.Convert(null, typeof(decimal?), null, Culture);

        Assert.Equal(0m, resultat);
    }

    [Fact]
    public void Convert_null_vers_int_nullable_retourne_zero()
    {
        var resultat = _convertisseur.Convert(null, typeof(int?), null, Culture);

        Assert.Equal(0, resultat);
    }

    [Fact]
    public void ConvertBack_null_vers_decimal_nullable_retourne_zero()
    {
        var resultat = _convertisseur.ConvertBack(null, typeof(decimal?), null, Culture);

        Assert.Equal(0m, resultat);
    }

    [Fact]
    public void ConvertBack_null_vers_int_nullable_retourne_zero()
    {
        var resultat = _convertisseur.ConvertBack(null, typeof(int?), null, Culture);

        Assert.Equal(0, resultat);
    }

    [Fact]
    public void Convert_decimal_vers_int_nullable_convertit_la_valeur()
    {
        var resultat = _convertisseur.Convert(2026m, typeof(int?), null, Culture);

        Assert.Equal(2026, resultat);
    }

    [Fact]
    public void ConvertBack_int_vers_decimal_nullable_convertit_la_valeur()
    {
        var resultat = _convertisseur.ConvertBack(30, typeof(decimal?), null, Culture);

        Assert.Equal(30m, resultat);
    }

    [Fact]
    public void Convert_null_avec_parametre_obligatoire_conserve_null()
    {
        var resultat = _convertisseur.Convert(
            null,
            typeof(decimal?),
            NombreNullableConverter.ParametreObligatoire,
            Culture);

        Assert.Null(resultat);
    }

    [Fact]
    public void ConvertBack_null_avec_parametre_obligatoire_conserve_null()
    {
        var resultat = _convertisseur.ConvertBack(
            null,
            typeof(int?),
            NombreNullableConverter.ParametreObligatoire,
            Culture);

        Assert.Null(resultat);
    }
}
