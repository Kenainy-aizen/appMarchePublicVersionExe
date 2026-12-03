using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Domain.Enums;
using SIGMPOffline.Services.Dashboard;
using SIGMPOffline.Services.Models;
using SIGMPOffline.Services.Suivi;
using SIGMPOffline.Services.Tests.Infrastructure;

namespace SIGMPOffline.Services.Tests;

/// <summary>Tests de la consommation budgétaire et des alertes de plafonnement des avenants.</summary>
public class CalculsFinanciersTests
{
    private static Marche UnMarche(
        decimal montant = 900_000m,
        int delai = 100,
        decimal variation = 0m,
        int prolongation = 0,
        string detail = "D1",
        StatutExecution statut = StatutExecution.EnCours)
    {
        var marche = new Marche
        {
            RefMarche = "M-001",
            ObjetMarche = "Réhabilitation route",
            MontantHT = montant,
            DelaiExecutionJours = delai,
            StatutExecution = statut,
            Dossier = new DossierDao { RefDossier = "DOS-1", NumPPMDetail = detail }
        };

        if (variation != 0 || prolongation != 0)
        {
            marche.Avenants.Add(new Avenant
            {
                NumAvenant = "AV1",
                VariationMontant = variation,
                ProlongationDelaiJours = prolongation
            });
        }

        return marche;
    }

    [Fact]
    public void Un_avenant_loin_du_seuil_ne_declenche_aucune_alerte()
    {
        // +20 % du montant (seuil 30 %) : sous les 80 % du seuil.
        var alertes = CalculsFinanciers.AlertesAvenants([UnMarche(variation: 180_000m)]);

        Assert.Empty(alertes);
    }

    [Fact]
    public void Un_avenant_proche_du_seuil_donne_une_alerte_orange()
    {
        var alerte = Assert.Single(CalculsFinanciers.AlertesAvenants([UnMarche(variation: 250_000m)]));

        Assert.Equal(NiveauAvenant.Attention, alerte.Niveau);
        Assert.True(alerte.EstAttention);
        Assert.False(alerte.EstDepassement);
    }

    [Fact]
    public void Un_avenant_au_seuil_donne_une_alerte_rouge()
    {
        var alerte = Assert.Single(CalculsFinanciers.AlertesAvenants([UnMarche(variation: 270_000m)]));

        Assert.Equal(NiveauAvenant.Depassement, alerte.Niveau);
        Assert.Equal(30m, alerte.PourcentageMontant);
    }

    [Fact]
    public void La_prolongation_de_delai_declenche_aussi_l_alerte()
    {
        var alerte = Assert.Single(CalculsFinanciers.AlertesAvenants([UnMarche(prolongation: 35)]));

        Assert.Equal(NiveauAvenant.Normal, alerte.NiveauMontant);
        Assert.Equal(NiveauAvenant.Depassement, alerte.NiveauDelai);
        Assert.Equal(NiveauAvenant.Depassement, alerte.Niveau);
    }

    [Fact]
    public void Une_baisse_de_montant_ne_declenche_pas_d_alerte()
    {
        Assert.Empty(CalculsFinanciers.AlertesAvenants([UnMarche(variation: -400_000m)]));
    }

    [Fact]
    public void Le_depassement_est_classe_avant_la_simple_surveillance()
    {
        var surveille = UnMarche(variation: 250_000m);
        surveille.RefMarche = "M-A";
        var depasse = UnMarche(variation: 500_000m);
        depasse.RefMarche = "M-B";

        var alertes = CalculsFinanciers.AlertesAvenants([surveille, depasse]);

        Assert.Equal(new[] { "M-B", "M-A" }, alertes.Select(a => a.RefMarche).ToArray());
    }

    [Fact]
    public void La_consommation_repartit_prevu_et_engage_par_trimestre_service_et_nature()
    {
        var detail = new PpmDetail
        {
            NumPPMDetail = "D1",
            NatureMarche = NatureMarche.Travaux,
            MontantEstimatif = 1_000_000m,
            DateAttributionPrevue = new DateOnly(2026, 5, 10),
            Beneficiaires =
            [
                new PpmBeneficiaire { Service = "SERV-A", Montant = 600_000m },
                new PpmBeneficiaire { Service = "SERV-B", Montant = 400_000m }
            ]
        };

        var financier = CalculsFinanciers.Calculer([detail], [UnMarche()], [UnMarche()]);

        var t2 = financier.ParTrimestre.Single(ligne => ligne.Libelle == "T2");
        Assert.Equal(1_000_000m, t2.Previsionnel);
        Assert.Equal(900_000m, t2.Engage);
        Assert.Equal(0m, financier.ParTrimestre.Single(ligne => ligne.Libelle == "T1").Previsionnel);

        var serviceA = financier.ParService.Single(ligne => ligne.Libelle == "SERV-A");
        Assert.Equal(600_000m, serviceA.Previsionnel);
        Assert.Equal(540_000m, serviceA.Engage);
        Assert.Equal(360_000m, financier.ParService.Single(ligne => ligne.Libelle == "SERV-B").Engage);

        Assert.Equal(4, financier.ParNature.Count);
        var travaux = financier.ParNature.Single(ligne => ligne.Nature == NatureMarche.Travaux);
        Assert.Equal(1_000_000m, travaux.Previsionnel);
        Assert.Equal(900_000m, travaux.Engage);
    }

    [Fact]
    public void L_engage_compte_les_avenants_et_ignore_les_marches_resilies()
    {
        var detail = new PpmDetail { NumPPMDetail = "D1", MontantEstimatif = 1_000_000m, DateLancementPrevue = new DateOnly(2026, 2, 1) };
        var actif = UnMarche(variation: 100_000m);
        var resilie = UnMarche(montant: 500_000m, statut: StatutExecution.Resilie);

        var financier = CalculsFinanciers.Calculer([detail], [actif, resilie], []);

        Assert.Equal(1_000_000m, financier.ParTrimestre.Single(ligne => ligne.Libelle == "T1").Engage);
    }

    [Fact]
    public void Les_lignes_sans_date_ni_service_sont_regroupees_a_part()
    {
        var detail = new PpmDetail { NumPPMDetail = "D9", MontantEstimatif = 250_000m };

        var financier = CalculsFinanciers.Calculer([detail], [], []);

        var sansDate = financier.ParTrimestre.Last();
        Assert.Equal("Sans date", sansDate.Libelle);
        Assert.Equal(250_000m, sansDate.Previsionnel);
        Assert.Equal("Service non renseigné", Assert.Single(financier.ParService).Libelle);
    }

    [Fact]
    public async Task Le_tableau_de_bord_expose_le_volet_financier_depuis_la_base()
    {
        await using var db = await TestDatabase.CreateAsync();
        await GraphSeeder.SeedMarcheAsync(db, refMarche: "M-001");
        var suivi = new SuiviExecutionService(db.UnitOfWork);
        await suivi.AjouterAvenantAsync("M-001", new Avenant { NumAvenant = "AV1", VariationMontant = 270_000m });
        var dashboard = new DashboardService(db.UnitOfWork);

        var instantane = await dashboard.ObtenirTableauDeBordAsync(new DashboardFiltre(2026));

        var financier = Assert.IsType<DashboardFinancier>(instantane.Financier);
        var travaux = financier.ParNature.Single(ligne => ligne.Nature == NatureMarche.Travaux);
        Assert.Equal(1_000_000m, travaux.Previsionnel);
        Assert.Equal(1_170_000m, travaux.Engage);
        var alerte = Assert.Single(financier.Avenants);
        Assert.Equal("M-001", alerte.RefMarche);
        Assert.True(alerte.EstDepassement);
    }
}
