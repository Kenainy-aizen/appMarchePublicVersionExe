using System.Globalization;

namespace SIGMPOffline.Services.Models;

/// <summary>
/// Compare, pour un regroupement donné (trimestre, service bénéficiaire…), le montant prévisionnel
/// du PPM au montant engagé par les marchés (avenants inclus).
/// </summary>
/// <param name="Libelle">Libellé du regroupement.</param>
/// <param name="Previsionnel">Montant prévisionnel inscrit au PPM.</param>
/// <param name="Engage">Montant engagé : montant HT des marchés, avenants inclus.</param>
public sealed record ConsommationBudgetaire(string Libelle, decimal Previsionnel, decimal Engage)
{
    /// <summary>Écart entre le prévisionnel et l'engagé (positif : reste à engager).</summary>
    public decimal Ecart => Previsionnel - Engage;

    /// <summary>Taux d'engagement en pourcentage, ou <c>null</c> si rien n'était prévu.</summary>
    public decimal? TauxEngagement => Previsionnel == 0 ? null : Math.Round(Engage * 100m / Previsionnel, 1);

    /// <summary>Valeur du prévisionnel utilisable par une barre de progression.</summary>
    public double PrevisionnelValeur => (double)Previsionnel;

    /// <summary>Valeur de l'engagé utilisable par une barre de progression.</summary>
    public double EngageValeur => (double)Engage;

    /// <summary>Prévisionnel formaté pour l'affichage.</summary>
    public string PrevisionnelAffiche => $"Prévu : {Montant(Previsionnel)}";

    /// <summary>Engagé formaté pour l'affichage, avec son taux.</summary>
    public string EngageAffiche => TauxEngagement is { } taux
        ? $"Engagé : {Montant(Engage)} ({taux.ToString("0.#", CultureInfo.GetCultureInfo("fr-FR"))} %)"
        : $"Engagé : {Montant(Engage)}";

    /// <summary>Formate un montant de façon compacte (« 1,2 M Ar », « 3,4 Md Ar ») pour les petits espaces.</summary>
    public static string MontantCompact(decimal valeur)
    {
        var francais = CultureInfo.GetCultureInfo("fr-FR");
        var absolu = Math.Abs(valeur);

        if (absolu >= 1_000_000_000m)
        {
            return $"{(valeur / 1_000_000_000m).ToString("0.#", francais)} Md Ar";
        }

        if (absolu >= 1_000_000m)
        {
            return $"{(valeur / 1_000_000m).ToString("0.#", francais)} M Ar";
        }

        if (absolu >= 1_000m)
        {
            return $"{(valeur / 1_000m).ToString("0.#", francais)} k Ar";
        }

        return $"{valeur.ToString("0", francais)} Ar";
    }

    /// <summary>Formate un montant en ariary avec séparateur de milliers.</summary>
    public static string Montant(decimal valeur)
        => valeur.ToString("N0", CultureInfo.InvariantCulture).Replace(',', ' ') + " Ar";
}
