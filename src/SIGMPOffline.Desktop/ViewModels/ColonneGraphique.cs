namespace SIGMPOffline.Desktop.ViewModels;

/// <summary>Colonne (ou paire de colonnes) d'un histogramme vertical, hauteurs déjà converties en pixels.</summary>
/// <param name="Libelle">Libellé sous la colonne.</param>
/// <param name="Etiquette">Valeur affichée au-dessus de la colonne.</param>
/// <param name="Detail">Texte détaillé (info-bulle).</param>
/// <param name="HauteurA">Hauteur de la première colonne.</param>
/// <param name="HauteurB">Hauteur de la seconde colonne (0 si une seule).</param>
/// <param name="DeuxColonnes">Vrai si la seconde colonne est affichée.</param>
public sealed record ColonneGraphique(
    string Libelle,
    string Etiquette,
    string Detail,
    double HauteurA,
    double HauteurB,
    bool DeuxColonnes)
{
    /// <summary>Hauteur de la zone de dessin des colonnes.</summary>
    public const double HauteurZone = 120d;

    /// <summary>Convertit une valeur en hauteur de colonne ; toute valeur positive reste visible.</summary>
    public static double Hauteur(double valeur, double maximum)
    {
        if (valeur <= 0 || maximum <= 0)
        {
            return 0d;
        }

        return Math.Max(2d, Math.Min(HauteurZone, valeur / maximum * HauteurZone));
    }
}
