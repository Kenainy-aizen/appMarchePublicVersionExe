using SIGMPOffline.Domain.Enums;

namespace SIGMPOffline.Services.Models;

/// <summary>Répartition des marchés par statut d'exécution.</summary>
/// <param name="Statut">Statut d'exécution.</param>
/// <param name="Nombre">Nombre de marchés dans ce statut.</param>
/// <param name="Pourcentage">Part du statut dans l'ensemble filtré, en pourcentage.</param>
public sealed record RepartitionStatut(
    StatutExecution Statut,
    int Nombre,
    double Pourcentage)
{
    /// <summary>Statut considéré comme terminé (clôture ou réception définitive).</summary>
    public bool EstTermine
        => Statut is StatutExecution.Cloture or StatutExecution.ReceptionDefinitive;

    /// <summary>Statut correspondant à une exécution active.</summary>
    public bool EstEnCours
        => Statut is StatutExecution.EnCours or StatutExecution.ReceptionProvisoire;

    /// <summary>Statut non démarré, affiché avec une couleur neutre.</summary>
    public bool EstNonDemarre => Statut == StatutExecution.NonDemarre;

    /// <summary>Statut interrompu (résilié ou annulé), affiché en rouge.</summary>
    public bool EstInterrompu
        => Statut is StatutExecution.Resilie or StatutExecution.Annule;
}
