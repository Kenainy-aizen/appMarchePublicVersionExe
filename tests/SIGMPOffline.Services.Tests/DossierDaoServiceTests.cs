using SIGMPOffline.Domain.Common;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Domain.Enums;
using SIGMPOffline.Services.Dao;
using SIGMPOffline.Services.Entreprises;
using SIGMPOffline.Services.Marches;
using SIGMPOffline.Services.Ppm;
using SIGMPOffline.Services.Tests.Infrastructure;

namespace SIGMPOffline.Services.Tests;

/// <summary>Tests du module DAO &amp; Attribution (CRUD dossiers, candidats, acheteurs).</summary>
public class DossierDaoServiceTests
{
    /// <summary>Crée un PPM avec une ligne de détail et retourne le n° de la ligne.</summary>
    private static async Task<string> SeedLignePpmAsync(TestDatabase db, string suffixe = "1")
    {
        var ppm = new PpmService(db.UnitOfWork);
        var numPpm = $"PPM-{suffixe}";
        var numDetail = $"D-{suffixe}";

        await ppm.CreerAsync(new PpmEntete
        {
            NumPPM = numPpm,
            AnneeExercice = 2026,
            AutoriteContractante = "PRMP Test",
            DateElaboration = new DateOnly(2026, 1, 1)
        });

        await ppm.AjouterDetailAsync(numPpm, new PpmDetail
        {
            NumPPMDetail = numDetail,
            NatureMarche = NatureMarche.Travaux,
            ObjetProjet = "Objet de test",
            MontantEstimatif = 1_000_000m,
            ModePassation = ModePassation.AppelOffresOuvert
        });

        return numDetail;
    }

    private static DossierDao NouveauDossier(string numDetail, string reference = "DOS-001") => new()
    {
        RefDossier = reference,
        NumPPMDetail = numDetail,
        ObjetDossier = "DAO de test",
        CoutCahierCharges = 25_000m,
        MontantCaution = 50_000m
    };

    private static async Task<Entreprise> NouvelleEntrepriseAsync(
        TestDatabase db,
        string numStat,
        string raisonSociale = "ACME")
        => await new EntrepriseService(db.UnitOfWork).AjouterAsync(new Entreprise
        {
            NumStat = numStat,
            NumNIF = $"NIF-{numStat}",
            RaisonSociale = raisonSociale
        });

    [Fact]
    public async Task CreerAsync_persiste_le_dossier()
    {
        await using var db = await TestDatabase.CreateAsync();
        var numDetail = await SeedLignePpmAsync(db);
        var service = new DossierDaoService(db.UnitOfWork);

        await service.CreerAsync(NouveauDossier(numDetail));

        var liste = await service.ListerAsync();
        var dossier = Assert.Single(liste);
        Assert.Equal("DOS-001", dossier.RefDossier);
        Assert.NotEqual(default, dossier.DateCreation);
    }

    [Fact]
    public async Task ListerAvecDetailsAsync_charge_la_ligne_ppm_les_candidats_et_les_acheteurs()
    {
        await using var db = await TestDatabase.CreateAsync();
        var numDetail = await SeedLignePpmAsync(db);
        var service = new DossierDaoService(db.UnitOfWork);
        await service.CreerAsync(NouveauDossier(numDetail));
        var entreprise = await NouvelleEntrepriseAsync(db, "S1", "Fournisseur");
        await service.AjouterAcheteurAsync("DOS-001", entreprise.IdEntreprise, new DateTime(2026, 1, 5));
        await service.AjouterCandidatAsync("DOS-001", entreprise.IdEntreprise, 1_000m);

        var liste = await service.ListerAvecDetailsAsync();

        var dossier = Assert.Single(liste);
        Assert.Equal("Objet de test", dossier.PpmDetail?.ObjetProjet);
        Assert.Single(dossier.Candidats);
        Assert.Single(dossier.Acheteurs);
        Assert.Equal("Fournisseur", dossier.Candidats.Single().Entreprise?.RaisonSociale);
        Assert.Equal("Fournisseur", dossier.Acheteurs.Single().Entreprise?.RaisonSociale);
    }

    [Fact]
    public async Task CreerAsync_refuse_une_reference_deja_existante()
    {
        await using var db = await TestDatabase.CreateAsync();
        var numDetail = await SeedLignePpmAsync(db);
        var service = new DossierDaoService(db.UnitOfWork);
        await service.CreerAsync(NouveauDossier(numDetail));

        await Assert.ThrowsAsync<DomainException>(
            () => service.CreerAsync(NouveauDossier(numDetail)));
    }

    [Fact]
    public async Task CreerAsync_leve_si_la_ligne_ppm_n_existe_pas()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new DossierDaoService(db.UnitOfWork);

        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => service.CreerAsync(NouveauDossier("D-INEXISTANT")));
    }

    [Fact]
    public async Task ModifierAsync_met_a_jour_les_champs()
    {
        await using var db = await TestDatabase.CreateAsync();
        var numDetail = await SeedLignePpmAsync(db);
        var service = new DossierDaoService(db.UnitOfWork);
        await service.CreerAsync(NouveauDossier(numDetail));

        var dossier = await service.ObtenirAsync("DOS-001");
        dossier.ObjetDossier = "Objet modifié";
        dossier.CoutCahierCharges = 30_000m;
        dossier.DateCreation = new DateTime(2025, 6, 15);

        await service.ModifierAsync(dossier);

        var relu = await service.ObtenirAsync("DOS-001");
        Assert.Equal("Objet modifié", relu.ObjetDossier);
        Assert.Equal(30_000m, relu.CoutCahierCharges);
        Assert.Equal(new DateTime(2025, 6, 15), relu.DateCreation);
    }

    [Fact]
    public async Task ModifierAsync_leve_si_absent()
    {
        await using var db = await TestDatabase.CreateAsync();
        var numDetail = await SeedLignePpmAsync(db);
        var service = new DossierDaoService(db.UnitOfWork);

        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => service.ModifierAsync(NouveauDossier(numDetail, "ABSENT")));
    }

    [Fact]
    public async Task SupprimerAsync_retire_le_dossier()
    {
        await using var db = await TestDatabase.CreateAsync();
        var numDetail = await SeedLignePpmAsync(db);
        var service = new DossierDaoService(db.UnitOfWork);
        await service.CreerAsync(NouveauDossier(numDetail));

        await service.SupprimerAsync("DOS-001");

        Assert.Empty(await service.ListerAsync());
    }

    [Fact]
    public async Task SupprimerAsync_leve_si_absent()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new DossierDaoService(db.UnitOfWork);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.SupprimerAsync("ABSENT"));
    }

    [Fact]
    public async Task AjouterCandidatAsync_refuse_une_entreprise_deja_candidate()
    {
        await using var db = await TestDatabase.CreateAsync();
        var numDetail = await SeedLignePpmAsync(db);
        var service = new DossierDaoService(db.UnitOfWork);
        await service.CreerAsync(NouveauDossier(numDetail));
        var entreprise = await NouvelleEntrepriseAsync(db, "S1");

        await service.AjouterAcheteurAsync("DOS-001", entreprise.IdEntreprise, new DateTime(2026, 1, 5));
        await service.AjouterCandidatAsync("DOS-001", entreprise.IdEntreprise, 100m);

        await Assert.ThrowsAsync<DomainException>(() =>
            service.AjouterCandidatAsync("DOS-001", entreprise.IdEntreprise, 200m));
    }

    [Fact]
    public async Task AjouterCandidatAsync_refuse_une_entreprise_inconnue()
    {
        await using var db = await TestDatabase.CreateAsync();
        var numDetail = await SeedLignePpmAsync(db);
        var service = new DossierDaoService(db.UnitOfWork);
        await service.CreerAsync(NouveauDossier(numDetail));

        await Assert.ThrowsAsync<EntityNotFoundException>(() =>
            service.AjouterCandidatAsync("DOS-001", 999, 100m));
    }

    [Fact]
    public async Task AjouterCandidatAsync_refuse_une_entreprise_non_acheteuse()
    {
        await using var db = await TestDatabase.CreateAsync();
        var numDetail = await SeedLignePpmAsync(db);
        var service = new DossierDaoService(db.UnitOfWork);
        var entreprise = await NouvelleEntrepriseAsync(db, "S1");
        await service.CreerAsync(NouveauDossier(numDetail));

        var exception = await Assert.ThrowsAsync<DomainException>(() =>
            service.AjouterCandidatAsync("DOS-001", entreprise.IdEntreprise, 100m));

        Assert.Contains("acheté", exception.Message);
    }

    [Fact]
    public async Task ModifierCandidatAsync_met_a_jour_l_offre_et_l_entreprise()
    {
        await using var db = await TestDatabase.CreateAsync();
        var numDetail = await SeedLignePpmAsync(db);
        var service = new DossierDaoService(db.UnitOfWork);
        var premiere = await NouvelleEntrepriseAsync(db, "S1", "ACME");
        var seconde = await NouvelleEntrepriseAsync(db, "S2", "ACME SARL");
        await service.CreerAsync(NouveauDossier(numDetail));
        await service.AjouterAcheteurAsync("DOS-001", premiere.IdEntreprise, new DateTime(2026, 1, 5));
        await service.AjouterAcheteurAsync("DOS-001", seconde.IdEntreprise, new DateTime(2026, 1, 6));

        var candidat = await service.AjouterCandidatAsync("DOS-001", premiere.IdEntreprise, 100m);

        await service.ModifierCandidatAsync("DOS-001", new Candidat
        {
            IdCandidat = candidat.IdCandidat,
            IdEntreprise = seconde.IdEntreprise,
            MontantOffre = 250m
        });

        var dossier = await service.ObtenirAsync("DOS-001");
        var relu = Assert.Single(dossier.Candidats);
        Assert.Equal(seconde.IdEntreprise, relu.IdEntreprise);
        Assert.Equal("ACME SARL", relu.Entreprise?.RaisonSociale);
        Assert.Equal(250m, relu.MontantOffre);
    }

    [Fact]
    public async Task ModifierCandidatAsync_refuse_une_entreprise_deja_candidate()
    {
        await using var db = await TestDatabase.CreateAsync();
        var numDetail = await SeedLignePpmAsync(db);
        var service = new DossierDaoService(db.UnitOfWork);
        var premiere = await NouvelleEntrepriseAsync(db, "S1");
        var seconde = await NouvelleEntrepriseAsync(db, "S2");
        await service.CreerAsync(NouveauDossier(numDetail));
        await service.AjouterAcheteurAsync("DOS-001", premiere.IdEntreprise, new DateTime(2026, 1, 5));
        await service.AjouterAcheteurAsync("DOS-001", seconde.IdEntreprise, new DateTime(2026, 1, 6));

        var a = await service.AjouterCandidatAsync("DOS-001", premiere.IdEntreprise, 100m);
        await service.AjouterCandidatAsync("DOS-001", seconde.IdEntreprise, 200m);

        await Assert.ThrowsAsync<DomainException>(() => service.ModifierCandidatAsync(
            "DOS-001",
            new Candidat
            {
                IdCandidat = a.IdCandidat,
                IdEntreprise = seconde.IdEntreprise,
                MontantOffre = 300m
            }));
    }

    [Fact]
    public async Task ModifierCandidatAsync_refuse_une_entreprise_non_acheteuse()
    {
        await using var db = await TestDatabase.CreateAsync();
        var numDetail = await SeedLignePpmAsync(db);
        var service = new DossierDaoService(db.UnitOfWork);
        var acheteuse = await NouvelleEntrepriseAsync(db, "S1");
        var nonAcheteuse = await NouvelleEntrepriseAsync(db, "S2");
        await service.CreerAsync(NouveauDossier(numDetail));
        await service.AjouterAcheteurAsync(
            "DOS-001", acheteuse.IdEntreprise, new DateTime(2026, 1, 5));

        var candidat = await service.AjouterCandidatAsync(
            "DOS-001", acheteuse.IdEntreprise, 100m);

        var exception = await Assert.ThrowsAsync<DomainException>(() =>
            service.ModifierCandidatAsync("DOS-001", new Candidat
            {
                IdCandidat = candidat.IdCandidat,
                IdEntreprise = nonAcheteuse.IdEntreprise,
                MontantOffre = 300m
            }));

        Assert.Contains("acheté", exception.Message);
    }

    [Fact]
    public async Task SupprimerCandidatAsync_retire_le_candidat()
    {
        await using var db = await TestDatabase.CreateAsync();
        var numDetail = await SeedLignePpmAsync(db);
        var service = new DossierDaoService(db.UnitOfWork);
        var entreprise = await NouvelleEntrepriseAsync(db, "S1");
        await service.CreerAsync(NouveauDossier(numDetail));
        await service.AjouterAcheteurAsync("DOS-001", entreprise.IdEntreprise, new DateTime(2026, 1, 5));
        var candidat = await service.AjouterCandidatAsync(
            "DOS-001", entreprise.IdEntreprise, 1_000m);

        await service.SupprimerCandidatAsync("DOS-001", candidat.IdCandidat);

        var dossier = await service.ObtenirAsync("DOS-001");
        Assert.Empty(dossier.Candidats);
    }

    [Fact]
    public async Task DesignerRetenuAsync_ne_conserve_qu_un_seul_retenu()
    {
        await using var db = await TestDatabase.CreateAsync();
        var numDetail = await SeedLignePpmAsync(db);
        var service = new DossierDaoService(db.UnitOfWork);
        var entrepriseA = await NouvelleEntrepriseAsync(db, "S1", "A");
        var entrepriseB = await NouvelleEntrepriseAsync(db, "S2", "B");
        await service.CreerAsync(NouveauDossier(numDetail));
        await service.AjouterAcheteurAsync(
            "DOS-001", entrepriseA.IdEntreprise, new DateTime(2026, 1, 5));
        await service.AjouterAcheteurAsync(
            "DOS-001", entrepriseB.IdEntreprise, new DateTime(2026, 1, 6));

        var a = await service.AjouterCandidatAsync("DOS-001", entrepriseA.IdEntreprise, 100m);
        var b = await service.AjouterCandidatAsync("DOS-001", entrepriseB.IdEntreprise, 200m);

        await service.DesignerRetenuAsync("DOS-001", a.IdCandidat);
        await service.DesignerRetenuAsync("DOS-001", b.IdCandidat);

        var dossier = await service.ObtenirAsync("DOS-001");
        Assert.Single(dossier.Candidats, c => c.EstRetenu);
        Assert.True(dossier.Candidats.Single(c => c.IdCandidat == b.IdCandidat).EstRetenu);
    }

    [Fact]
    public async Task AjouterAcheteurAsync_refuse_une_entreprise_deja_acheteuse()
    {
        await using var db = await TestDatabase.CreateAsync();
        var numDetail = await SeedLignePpmAsync(db);
        var service = new DossierDaoService(db.UnitOfWork);
        var entreprise = await NouvelleEntrepriseAsync(db, "S1");
        await service.CreerAsync(NouveauDossier(numDetail));

        await service.AjouterAcheteurAsync(
            "DOS-001", entreprise.IdEntreprise, new DateTime(2026, 1, 5));

        await Assert.ThrowsAsync<DomainException>(() => service.AjouterAcheteurAsync(
            "DOS-001", entreprise.IdEntreprise, new DateTime(2026, 1, 6)));
    }

    [Fact]
    public async Task ModifierAcheteurAsync_change_l_entreprise_et_la_date()
    {
        await using var db = await TestDatabase.CreateAsync();
        var numDetail = await SeedLignePpmAsync(db);
        var service = new DossierDaoService(db.UnitOfWork);
        var premiere = await NouvelleEntrepriseAsync(db, "S1", "Fournisseur X");
        var seconde = await NouvelleEntrepriseAsync(db, "S2", "Fournisseur Y");
        await service.CreerAsync(NouveauDossier(numDetail));

        var acheteur = await service.AjouterAcheteurAsync(
            "DOS-001", premiere.IdEntreprise, new DateTime(2026, 1, 5));

        await service.ModifierAcheteurAsync("DOS-001", new AcheteurDao
        {
            IdAcheteur = acheteur.IdAcheteur,
            IdEntreprise = seconde.IdEntreprise,
            DateAchat = new DateTime(2026, 1, 8)
        });

        var dossier = await service.ObtenirAsync("DOS-001");
        var relu = Assert.Single(dossier.Acheteurs);
        Assert.Equal(seconde.IdEntreprise, relu.IdEntreprise);
        Assert.Equal("Fournisseur Y", relu.Entreprise?.RaisonSociale);
        Assert.Equal(new DateTime(2026, 1, 8), relu.DateAchat);
    }

    [Fact]
    public async Task SupprimerAcheteurAsync_retire_l_acheteur()
    {
        await using var db = await TestDatabase.CreateAsync();
        var numDetail = await SeedLignePpmAsync(db);
        var service = new DossierDaoService(db.UnitOfWork);
        var entreprise = await NouvelleEntrepriseAsync(db, "S1");
        await service.CreerAsync(NouveauDossier(numDetail));
        var acheteur = await service.AjouterAcheteurAsync(
            "DOS-001", entreprise.IdEntreprise, new DateTime(2026, 1, 5));

        await service.SupprimerAcheteurAsync("DOS-001", acheteur.IdAcheteur);

        var dossier = await service.ObtenirAsync("DOS-001");
        Assert.Empty(dossier.Acheteurs);
    }

    [Fact]
    public async Task SupprimerAcheteurAsync_refuse_le_titulaire_du_marche()
    {
        await using var db = await TestDatabase.CreateAsync();
        var numDetail = await SeedLignePpmAsync(db);
        var service = new DossierDaoService(db.UnitOfWork);
        var entreprise = await NouvelleEntrepriseAsync(db, "S1");
        await service.CreerAsync(NouveauDossier(numDetail));
        var acheteur = await service.AjouterAcheteurAsync(
            "DOS-001", entreprise.IdEntreprise, new DateTime(2026, 1, 5));

        await new MarcheService(db.UnitOfWork).CreerDepuisDossierAsync(new Marche
        {
            RefMarche = "M-DOS-001",
            RefDossier = "DOS-001",
            IdEntrepriseTitulaire = entreprise.IdEntreprise,
            ObjetMarche = "Marché de test",
            MontantHT = 1_000_000m,
            DelaiExecutionJours = 30
        });

        var exception = await Assert.ThrowsAsync<DomainException>(
            () => service.SupprimerAcheteurAsync("DOS-001", acheteur.IdAcheteur));

        Assert.Contains("titulaire", exception.Message);
        Assert.Single((await service.ObtenirAsync("DOS-001")).Acheteurs);
    }
}
