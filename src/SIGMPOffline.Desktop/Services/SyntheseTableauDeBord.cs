using SIGMPOffline.Services.Models;

namespace SIGMPOffline.Desktop.Services;

/// <summary>Contenu figé du tableau de bord, prêt à être exporté (PDF ou Excel) pour les réunions de la CRM.</summary>
public sealed record SyntheseTableauDeBord(
    string Exercice,
    string Statut,
    DateTime DateEdition,
    DashboardKpi Kpi,
    IReadOnlyList<ConsommationBudgetaire> ParTrimestre,
    IReadOnlyList<ConsommationBudgetaire> ParService,
    IReadOnlyList<ConsommationBudgetaire> ParNature,
    IReadOnlyList<AlerteAvenant> Avenants,
    IReadOnlyList<AlerteRetard> Retards);
