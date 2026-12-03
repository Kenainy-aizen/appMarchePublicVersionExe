namespace SIGMPOffline.Domain.Common;

/// <summary>
/// Seuils de plafonnement des avenants, utilisés par les alertes du tableau de bord.
/// Valeurs à confirmer auprès du texte réglementaire applicable (Code des marchés publics, ARMP)
/// et à ajuster ici si besoin : c'est le seul endroit où elles sont définies.
/// </summary>
public static class SeuilsAvenants
{
    /// <summary>Augmentation cumulée maximale du montant par avenants, en % du montant initial du marché.</summary>
    public const decimal SeuilMontantPourcent = 30m;

    /// <summary>Prolongation cumulée maximale du délai par avenants, en % du délai contractuel initial.</summary>
    public const decimal SeuilDelaiPourcent = 30m;

    /// <summary>Part du seuil à partir de laquelle l'alerte « à surveiller » (orange) se déclenche.</summary>
    public const decimal RatioPreAlerte = 0.8m;
}
