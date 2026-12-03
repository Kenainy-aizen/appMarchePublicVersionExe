using System.Globalization;
using SIGMPOffline.Domain.Common;

namespace SIGMPOffline.Services.Models;

/// <summary>Niveau d'alerte de plafonnement des avenants.</summary>
public enum NiveauAvenant
{
    /// <summary>Loin du seuil : aucune alerte.</summary>
    Normal = 0,

    /// <summary>Proche du seuil légal (indicateur orange).</summary>
    Attention = 1,

    /// <summary>Seuil atteint ou dépassé (indicateur rouge).</summary>
    Depassement = 2
}

/// <summary>Marché dont les avenants cumulés approchent ou dépassent le plafond autorisé.</summary>
/// <param name="RefMarche">Référence du marché.</param>
/// <param name="ObjetMarche">Objet du marché.</param>
/// <param name="MontantInitial">Montant HT initial.</param>
/// <param name="VariationMontant">Variation cumulée du montant par avenants.</param>
/// <param name="PourcentageMontant">Variation du montant en % du montant initial (0 si baisse).</param>
/// <param name="DelaiInitialJours">Délai contractuel initial en jours.</param>
/// <param name="ProlongationJours">Prolongation cumulée du délai par avenants, en jours.</param>
/// <param name="PourcentageDelai">Prolongation en % du délai initial.</param>
/// <param name="NiveauMontant">Niveau d'alerte sur le montant.</param>
/// <param name="NiveauDelai">Niveau d'alerte sur le délai.</param>
public sealed record AlerteAvenant(
    string RefMarche,
    string ObjetMarche,
    decimal MontantInitial,
    decimal VariationMontant,
    decimal PourcentageMontant,
    int DelaiInitialJours,
    int ProlongationJours,
    decimal PourcentageDelai,
    NiveauAvenant NiveauMontant,
    NiveauAvenant NiveauDelai)
{
    private static readonly CultureInfo CultureFrancaise = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>Niveau le plus grave entre montant et délai.</summary>
    public NiveauAvenant Niveau => NiveauMontant >= NiveauDelai ? NiveauMontant : NiveauDelai;

    /// <summary>Vrai si le seuil est atteint ou dépassé (rouge).</summary>
    public bool EstDepassement => Niveau == NiveauAvenant.Depassement;

    /// <summary>Vrai si le marché est proche du seuil (orange).</summary>
    public bool EstAttention => Niveau == NiveauAvenant.Attention;

    /// <summary>Libellé du badge.</summary>
    public string LibelleNiveau => EstDepassement ? "Seuil dépassé" : "À surveiller";

    /// <summary>Résumé de la variation de montant.</summary>
    public string ResumeMontant
        => $"Montant : +{PourcentageMontant.ToString("0.#", CultureFrancaise)} % (seuil {SeuilsAvenants.SeuilMontantPourcent.ToString("0.#", CultureFrancaise)} %)";

    /// <summary>Résumé de la prolongation de délai.</summary>
    public string ResumeDelai
        => $"Délai : +{PourcentageDelai.ToString("0.#", CultureFrancaise)} % (seuil {SeuilsAvenants.SeuilDelaiPourcent.ToString("0.#", CultureFrancaise)} %)";

    /// <summary>Échelle des jauges, en % du seuil : vert jusqu'à 80, orange jusqu'à 100, rouge au-delà jusqu'à 150.</summary>
    public const double EchelleJauge = 150d;

    /// <summary>Position de la jauge de montant (en % du seuil, plafonnée à l'échelle).</summary>
    public double JaugeMontant => PositionJauge(PourcentageMontant, SeuilsAvenants.SeuilMontantPourcent);

    /// <summary>Position de la jauge de délai (en % du seuil, plafonnée à l'échelle).</summary>
    public double JaugeDelai => PositionJauge(PourcentageDelai, SeuilsAvenants.SeuilDelaiPourcent);

    /// <summary>Le montant est proche du seuil (orange).</summary>
    public bool MontantEstAttention => NiveauMontant == NiveauAvenant.Attention;

    /// <summary>Le montant a atteint le seuil (rouge).</summary>
    public bool MontantEstDepassement => NiveauMontant == NiveauAvenant.Depassement;

    /// <summary>Le délai est proche du seuil (orange).</summary>
    public bool DelaiEstAttention => NiveauDelai == NiveauAvenant.Attention;

    /// <summary>Le délai a atteint le seuil (rouge).</summary>
    public bool DelaiEstDepassement => NiveauDelai == NiveauAvenant.Depassement;

    private static double PositionJauge(decimal pourcentage, decimal seuil)
        => Math.Min(EchelleJauge, (double)(pourcentage * 100m / seuil));

    /// <summary>Plus forte proportion du seuil atteinte, pour le tri.</summary>
    public decimal RatioSeuil => Math.Max(
        PourcentageMontant / SeuilsAvenants.SeuilMontantPourcent,
        PourcentageDelai / SeuilsAvenants.SeuilDelaiPourcent);
}
