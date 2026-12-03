using SIGMPOffline.Domain.Common;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Domain.Enums;
using SIGMPOffline.Services.Models;

namespace SIGMPOffline.Services.Dashboard;

/// <summary>
/// Calculs financiers du tableau de bord : consommation budgétaire (prévisionnel du PPM contre engagé des marchés)
/// et alertes de plafonnement des avenants.
/// </summary>
/// <remarks>
/// Le « montant engagé » d'un marché est son montant HT avenants inclus ; les marchés résiliés ou annulés ne comptent pas.
/// La base ne contient pas de montant réellement décaissé : l'exécution financière (paiements) n'est donc pas mesurée.
/// </remarks>
public static class CalculsFinanciers
{
    private const string LibelleSansDate = "Sans date";
    private const string LibelleSansService = "Service non renseigné";

    private static readonly NatureMarche[] OrdreNatures =
    [
        NatureMarche.Fournitures,
        NatureMarche.Travaux,
        NatureMarche.PrestationsIntellectuelles,
        NatureMarche.Services
    ];

    /// <summary>Calcule le volet financier du tableau de bord.</summary>
    /// <param name="details">Lignes du PPM (avec bénéficiaires) de l'exercice demandé.</param>
    /// <param name="marchesExercice">Marchés de l'exercice, tous statuts confondus (base de l'engagé).</param>
    /// <param name="marchesFiltres">Marchés après tous les filtres (base des alertes d'avenants).</param>
    public static DashboardFinancier Calculer(
        IReadOnlyList<PpmDetail> details,
        IReadOnlyList<Marche> marchesExercice,
        IReadOnlyList<Marche> marchesFiltres)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(marchesExercice);
        ArgumentNullException.ThrowIfNull(marchesFiltres);

        var engageParDetail = EngageParDetail(marchesExercice);

        return new DashboardFinancier(
            ParTrimestre(details, engageParDetail),
            ParService(details, engageParDetail),
            ParNature(details, engageParDetail),
            AlertesAvenants(marchesFiltres));
    }

    /// <summary>Montant HT d'un marché après avenants.</summary>
    public static decimal MontantEngage(Marche marche)
        => marche.MontantHT + marche.Avenants.Sum(avenant => avenant.VariationMontant);

    /// <summary>Marchés dont les avenants cumulés approchent ou dépassent les seuils, du plus grave au moins grave.</summary>
    public static IReadOnlyList<AlerteAvenant> AlertesAvenants(IReadOnlyList<Marche> marches)
    {
        var alertes = new List<AlerteAvenant>();

        foreach (var marche in marches)
        {
            if (marche.Avenants.Count == 0)
            {
                continue;
            }

            var variation = marche.Avenants.Sum(avenant => avenant.VariationMontant);
            var prolongation = marche.Avenants.Sum(avenant => avenant.ProlongationDelaiJours);

            var pourcentageMontant = marche.MontantHT > 0 && variation > 0
                ? variation * 100m / marche.MontantHT
                : 0m;
            var pourcentageDelai = marche.DelaiExecutionJours > 0 && prolongation > 0
                ? prolongation * 100m / marche.DelaiExecutionJours
                : 0m;

            var niveauMontant = Niveau(pourcentageMontant, SeuilsAvenants.SeuilMontantPourcent);
            var niveauDelai = Niveau(pourcentageDelai, SeuilsAvenants.SeuilDelaiPourcent);
            if (niveauMontant == NiveauAvenant.Normal && niveauDelai == NiveauAvenant.Normal)
            {
                continue;
            }

            alertes.Add(new AlerteAvenant(
                marche.RefMarche,
                marche.ObjetMarche,
                marche.MontantHT,
                variation,
                Math.Round(pourcentageMontant, 1),
                marche.DelaiExecutionJours,
                prolongation,
                Math.Round(pourcentageDelai, 1),
                niveauMontant,
                niveauDelai));
        }

        return alertes
            .OrderByDescending(alerte => alerte.Niveau)
            .ThenByDescending(alerte => alerte.RatioSeuil)
            .ThenBy(alerte => alerte.RefMarche, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static NiveauAvenant Niveau(decimal pourcentage, decimal seuil)
    {
        if (pourcentage >= seuil)
        {
            return NiveauAvenant.Depassement;
        }

        return pourcentage >= seuil * SeuilsAvenants.RatioPreAlerte
            ? NiveauAvenant.Attention
            : NiveauAvenant.Normal;
    }

    private static Dictionary<string, decimal> EngageParDetail(IReadOnlyList<Marche> marches)
        => marches
            .Where(marche => marche.StatutExecution is not (StatutExecution.Resilie or StatutExecution.Annule))
            .Where(marche => !string.IsNullOrEmpty(marche.Dossier?.NumPPMDetail))
            .GroupBy(marche => marche.Dossier!.NumPPMDetail, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(groupe => groupe.Key, groupe => groupe.Sum(MontantEngage), StringComparer.OrdinalIgnoreCase);

    private static decimal Engage(IReadOnlyDictionary<string, decimal> engageParDetail, PpmDetail detail)
        => engageParDetail.TryGetValue(detail.NumPPMDetail, out var montant) ? montant : 0m;

    private static IReadOnlyList<ConsommationBudgetaire> ParTrimestre(
        IReadOnlyList<PpmDetail> details, IReadOnlyDictionary<string, decimal> engageParDetail)
    {
        var resultat = new List<ConsommationBudgetaire>();

        for (var trimestre = 1; trimestre <= 4; trimestre++)
        {
            var lignes = details.Where(detail => TrimestrePrevu(detail) == trimestre).ToList();
            resultat.Add(new ConsommationBudgetaire(
                $"T{trimestre}",
                lignes.Sum(detail => detail.MontantEstimatif),
                lignes.Sum(detail => Engage(engageParDetail, detail))));
        }

        var sansDate = details.Where(detail => TrimestrePrevu(detail) is null).ToList();
        var previsionnelSansDate = sansDate.Sum(detail => detail.MontantEstimatif);
        var engageSansDate = sansDate.Sum(detail => Engage(engageParDetail, detail));
        if (previsionnelSansDate != 0 || engageSansDate != 0)
        {
            resultat.Add(new ConsommationBudgetaire(LibelleSansDate, previsionnelSansDate, engageSansDate));
        }

        return resultat;
    }

    private static IReadOnlyList<ConsommationBudgetaire> ParService(
        IReadOnlyList<PpmDetail> details, IReadOnlyDictionary<string, decimal> engageParDetail)
    {
        var cumul = new Dictionary<string, (decimal Previsionnel, decimal Engage)>(StringComparer.OrdinalIgnoreCase);

        void Ajouter(string? service, decimal previsionnel, decimal engage)
        {
            var cle = string.IsNullOrWhiteSpace(service) ? LibelleSansService : service.Trim();
            cumul.TryGetValue(cle, out var courant);
            cumul[cle] = (courant.Previsionnel + previsionnel, courant.Engage + engage);
        }

        foreach (var detail in details)
        {
            var engage = Engage(engageParDetail, detail);
            var beneficiaires = detail.Beneficiaires.ToList();

            if (beneficiaires.Count == 0)
            {
                Ajouter(null, detail.MontantEstimatif, engage);
                continue;
            }

            // L'engagé d'un marché est réparti entre les services au prorata de leur part du prévisionnel.
            var total = beneficiaires.Sum(beneficiaire => beneficiaire.Montant);
            foreach (var beneficiaire in beneficiaires)
            {
                var part = total > 0 ? beneficiaire.Montant / total : 1m / beneficiaires.Count;
                Ajouter(beneficiaire.Service, beneficiaire.Montant, engage * part);
            }
        }

        return cumul
            .Select(entree => new ConsommationBudgetaire(entree.Key, entree.Value.Previsionnel, entree.Value.Engage))
            .OrderByDescending(ligne => ligne.Previsionnel)
            .ThenBy(ligne => ligne.Libelle, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IReadOnlyList<ConsommationNature> ParNature(
        IReadOnlyList<PpmDetail> details, IReadOnlyDictionary<string, decimal> engageParDetail)
        => OrdreNatures
            .Select(nature =>
            {
                var lignes = details.Where(detail => detail.NatureMarche == nature).ToList();
                return new ConsommationNature(
                    nature,
                    lignes.Sum(detail => detail.MontantEstimatif),
                    lignes.Sum(detail => Engage(engageParDetail, detail)));
            })
            .ToList();

    /// <summary>Trimestre prévu : date d'attribution prévue, sinon ouverture des plis, sinon lancement.</summary>
    private static int? TrimestrePrevu(PpmDetail detail)
    {
        var date = detail.DateAttributionPrevue ?? detail.DateOuverturePlisPrevue ?? detail.DateLancementPrevue;
        return date is null ? null : ((date.Value.Month - 1) / 3) + 1;
    }
}
