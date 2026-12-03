namespace SIGMPOffline.Services.Models;

/// <summary>Volet financier du tableau de bord : consommation budgétaire et alertes d'avenants.</summary>
/// <param name="ParTrimestre">Prévisionnel et engagé par trimestre prévu au PPM.</param>
/// <param name="ParService">Prévisionnel et engagé par service bénéficiaire.</param>
/// <param name="ParNature">Prévisionnel et engagé par nature de marché.</param>
/// <param name="Avenants">Marchés proches du plafond d'avenants ou l'ayant dépassé.</param>
public sealed record DashboardFinancier(
    IReadOnlyList<ConsommationBudgetaire> ParTrimestre,
    IReadOnlyList<ConsommationBudgetaire> ParService,
    IReadOnlyList<ConsommationNature> ParNature,
    IReadOnlyList<AlerteAvenant> Avenants)
{
    /// <summary>Volet vide (aucune donnée).</summary>
    public static DashboardFinancier Vide { get; } = new([], [], [], []);
}
