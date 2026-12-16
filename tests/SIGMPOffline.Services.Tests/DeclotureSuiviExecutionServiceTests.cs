using SIGMPOffline.Domain.Common;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Domain.Enums;
using SIGMPOffline.Services.Dashboard;
using SIGMPOffline.Services.Suivi;
using SIGMPOffline.Services.Tests.Infrastructure;

namespace SIGMPOffline.Services.Tests;

/// <summary>Tests de la déclôture d'un marché (réouverture contrôlée et tracée).</summary>
public class DeclotureSuiviExecutionServiceTests
{
    private static SuiviExecutionService CreerService(TestDatabase db, bool administrateur = true)
        => new(db.UnitOfWork, new FakeAuthService
        {
            EstAdministrateur = administrateur,
            UtilisateurActif = new Utilisateur
            {
                IdUtilisateur = 1,
                NomUtilisateur = "admin-prmp",
                EstAdministrateur = administrateur
            }
        });

    [Fact]
    public async Task Decloturer_avec_reception_definitive_restaure_le_statut_et_conserve_les_dates()
    {
        await using var db = await TestDatabase.CreateAsync();
        await GraphSeeder.SeedMarcheAsync(db);
        var service = CreerService(db);

        var os = new DateOnly(2026, 2, 1);
        var provisoire = new DateOnly(2026, 3, 1);
        var definitive = new DateOnly(2026, 4, 1);
        await service.EmettreOrdreServiceAsync("M-001", os);
        await service.EnregistrerReceptionProvisoireAsync("M-001", provisoire);
        await service.EnregistrerReceptionDefinitiveAsync("M-001", definitive);
        await service.CloturerAsync("M-001", new DateOnly(2026, 6, 1));

        await service.DecloturerAsync("M-001", "Clôture effectuée par erreur");

        var marche = await db.UnitOfWork.Marches.GetWithExecutionAsync("M-001");
        Assert.NotNull(marche);
        Assert.Equal(StatutExecution.ReceptionDefinitive, marche!.StatutExecution);
        Assert.NotNull(marche.Suivi);
        Assert.False(marche.Suivi!.EstCloture);
        Assert.Null(marche.Suivi.DateCloture);
        Assert.Equal(os, marche.Suivi.DateOS);
        Assert.Equal(provisoire, marche.Suivi.DateReceptionProvisoire);
        Assert.Equal(definitive, marche.Suivi.DateReceptionDefinitive);
    }

    [Fact]
    public async Task Decloturer_avec_reception_provisoire_restaure_le_statut()
    {
        await using var db = await TestDatabase.CreateAsync();
        await GraphSeeder.SeedMarcheAsync(db);
        var service = CreerService(db);

        await service.EmettreOrdreServiceAsync("M-001", new DateOnly(2026, 2, 1));
        await service.EnregistrerReceptionProvisoireAsync("M-001", new DateOnly(2026, 3, 1));
        await service.CloturerAsync("M-001", new DateOnly(2026, 6, 1));

        await service.DecloturerAsync("M-001", "Réouverture demandée");

        var marche = await db.UnitOfWork.Marches.GetWithExecutionAsync("M-001");
        Assert.NotNull(marche);
        Assert.Equal(StatutExecution.ReceptionProvisoire, marche!.StatutExecution);
        Assert.False(marche.Suivi!.EstCloture);
    }

    [Fact]
    public async Task Decloturer_avec_os_seul_restaure_le_statut_en_cours()
    {
        await using var db = await TestDatabase.CreateAsync();
        await GraphSeeder.SeedMarcheAsync(db);
        var service = CreerService(db);

        await service.EmettreOrdreServiceAsync("M-001", new DateOnly(2026, 2, 1));
        await service.CloturerAsync("M-001", new DateOnly(2026, 6, 1));

        await service.DecloturerAsync("M-001", "Réouverture demandée");

        var marche = await db.UnitOfWork.Marches.GetWithExecutionAsync("M-001");
        Assert.NotNull(marche);
        Assert.Equal(StatutExecution.EnCours, marche!.StatutExecution);
        Assert.False(marche.Suivi!.EstCloture);
    }

    [Fact]
    public async Task Decloturer_sans_suivi_restaure_le_statut_non_demarre()
    {
        await using var db = await TestDatabase.CreateAsync();
        await GraphSeeder.SeedMarcheAsync(db);
        var service = CreerService(db);

        await service.CloturerAsync("M-001", new DateOnly(2026, 6, 1));

        await service.DecloturerAsync("M-001", "Réouverture demandée");

        var marche = await db.UnitOfWork.Marches.GetWithExecutionAsync("M-001");
        Assert.NotNull(marche);
        Assert.Equal(StatutExecution.NonDemarre, marche!.StatutExecution);
        Assert.False(marche.Suivi!.EstCloture);
    }

    [Fact]
    public async Task Decloturer_refuse_un_marche_non_cloture()
    {
        await using var db = await TestDatabase.CreateAsync();
        await GraphSeeder.SeedMarcheAsync(db);
        var service = CreerService(db);

        var exception = await Assert.ThrowsAsync<DomainException>(
            () => service.DecloturerAsync("M-001", "Réouverture demandée"));

        Assert.Contains("n'est pas clôturé", exception.Message);
    }

    [Fact]
    public async Task Decloturer_refuse_un_motif_vide()
    {
        await using var db = await TestDatabase.CreateAsync();
        await GraphSeeder.SeedMarcheAsync(db);
        var service = CreerService(db);
        await service.CloturerAsync("M-001", new DateOnly(2026, 6, 1));

        var exception = await Assert.ThrowsAsync<DomainException>(
            () => service.DecloturerAsync("M-001", "   "));

        Assert.Contains("motif", exception.Message);
        Assert.Contains("obligatoire", exception.Message);
    }

    [Theory]
    [InlineData(StatutExecution.Resilie)]
    [InlineData(StatutExecution.Annule)]
    public async Task Decloturer_refuse_un_marche_resilie_ou_annule(StatutExecution statut)
    {
        await using var db = await TestDatabase.CreateAsync();
        await GraphSeeder.SeedMarcheAsync(db);
        var service = CreerService(db);
        await service.CloturerAsync("M-001", new DateOnly(2026, 6, 1));

        var marche = await db.UnitOfWork.Marches.GetWithExecutionAsync("M-001");
        Assert.NotNull(marche);
        marche!.StatutExecution = statut;
        db.UnitOfWork.Marches.Update(marche);
        await db.UnitOfWork.SaveChangesAsync();

        var exception = await Assert.ThrowsAsync<DomainException>(
            () => service.DecloturerAsync("M-001", "Réouverture demandée"));

        Assert.Contains("ne peut pas être déclôturé", exception.Message);
    }

    [Fact]
    public async Task Decloturer_refuse_un_utilisateur_non_administrateur()
    {
        await using var db = await TestDatabase.CreateAsync();
        await GraphSeeder.SeedMarcheAsync(db);
        var service = CreerService(db);
        await service.CloturerAsync("M-001", new DateOnly(2026, 6, 1));

        var serviceNonAdmin = CreerService(db, administrateur: false);
        var exception = await Assert.ThrowsAsync<DomainException>(
            () => serviceNonAdmin.DecloturerAsync("M-001", "Réouverture demandée"));

        Assert.Contains("administrateur", exception.Message);
    }

    [Fact]
    public async Task Apres_decloture_un_avenant_et_une_nouvelle_cloture_sont_possibles()
    {
        await using var db = await TestDatabase.CreateAsync();
        await GraphSeeder.SeedMarcheAsync(db);
        var service = CreerService(db);
        await service.CloturerAsync("M-001", new DateOnly(2026, 6, 1));

        await service.DecloturerAsync("M-001", "Réouverture demandée");

        var avenant = await service.AjouterAvenantAsync("M-001", new Avenant
        {
            NumAvenant = "AV-02",
            Motif = "Travaux supplémentaires",
            ProlongationDelaiJours = 10
        });
        Assert.Equal("AV-02", avenant.NumAvenant);

        await service.CloturerAsync("M-001", new DateOnly(2026, 7, 1));

        var marche = await db.UnitOfWork.Marches.GetWithExecutionAsync("M-001");
        Assert.NotNull(marche);
        Assert.Equal(StatutExecution.Cloture, marche!.StatutExecution);
        Assert.True(marche.Suivi!.EstCloture);
    }

    [Fact]
    public async Task Decloturer_ecrit_une_ligne_d_historique_avec_le_motif()
    {
        await using var db = await TestDatabase.CreateAsync();
        await GraphSeeder.SeedMarcheAsync(db);
        var service = CreerService(db);
        var ancienneCloture = new DateOnly(2026, 6, 1);
        await service.CloturerAsync("M-001", ancienneCloture);

        await service.DecloturerAsync("M-001", "Clôture effectuée par erreur");

        var evenement = db.Context.HistoriqueEvenements
            .Single(x => x.Action == "Déclôture du marché");
        Assert.Equal("M-001", evenement.ReferenceEntite);
        Assert.Equal(nameof(Marche), evenement.TypeEntite);
        Assert.Contains("Clôture effectuée par erreur", evenement.Detail);
        Assert.Contains("01/06/2026", evenement.Detail);
        Assert.Equal("admin-prmp", evenement.NomUtilisateur);
    }

    [Fact]
    public async Task Apres_decloture_les_indicateurs_du_tableau_de_bord_sont_recalcules()
    {
        await using var db = await TestDatabase.CreateAsync();
        await GraphSeeder.SeedMarcheAsync(db);
        var service = CreerService(db);
        var dashboard = new DashboardService(db.UnitOfWork);
        await service.EmettreOrdreServiceAsync("M-001", new DateOnly(2026, 2, 1));
        await service.CloturerAsync("M-001", new DateOnly(2026, 6, 1));

        var avant = await dashboard.ObtenirKpiAsync();
        Assert.Equal(1, avant.MarchesClotures);

        await service.DecloturerAsync("M-001", "Réouverture demandée");

        var apres = await dashboard.ObtenirKpiAsync();
        Assert.Equal(0, apres.MarchesClotures);
        Assert.Equal(1, apres.MarchesEnCours);
    }
}
