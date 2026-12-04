using SIGMPOffline.Domain.Common;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Domain.Enums;
using SIGMPOffline.Services.Dao;
using SIGMPOffline.Services.Entreprises;
using SIGMPOffline.Services.Ppm;
using SIGMPOffline.Services.Tests.Infrastructure;

namespace SIGMPOffline.Services.Tests;

/// <summary>Tests du référentiel unique des entreprises.</summary>
public class EntrepriseServiceTests
{
    private static Entreprise Nouvelle(
        string numStat = "STAT-001",
        string numNif = "NIF-001",
        string raisonSociale = "ACME BTP",
        string? email = null,
        string? telephone = null)
        => new()
        {
            NumStat = numStat,
            NumNIF = numNif,
            RaisonSociale = raisonSociale,
            Email = email,
            Telephone = telephone
        };

    [Fact]
    public async Task AjouterAsync_normalise_les_champs_et_persiste()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new EntrepriseService(db.UnitOfWork);

        var ajoutee = await service.AjouterAsync(Nouvelle(
            numStat: "  stat-001 ",
            numNif: " nif-001 ",
            raisonSociale: "  ACME BTP  ",
            email: " Contact@ACME.MG ",
            telephone: "0341234567"));

        Assert.Equal("STAT-001", ajoutee.NumStat);
        Assert.Equal("NIF-001", ajoutee.NumNIF);
        Assert.Equal("ACME BTP", ajoutee.RaisonSociale);
        Assert.Equal("contact@acme.mg", ajoutee.Email);
        Assert.Equal("+261 34 12 345 67", ajoutee.Telephone);
    }

    [Theory]
    [InlineData("034 12 345 67")]
    [InlineData("0341234567")]
    [InlineData("+261 34 12 345 67")]
    [InlineData("+261341234567")]
    public async Task AjouterAsync_accepte_les_formats_de_telephone_malgache(string telephone)
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new EntrepriseService(db.UnitOfWork);

        var ajoutee = await service.AjouterAsync(Nouvelle(telephone: telephone));

        Assert.Equal("+261 34 12 345 67", ajoutee.Telephone);
    }

    [Fact]
    public async Task AjouterAsync_refuse_un_telephone_invalide()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new EntrepriseService(db.UnitOfWork);

        await Assert.ThrowsAsync<DomainException>(
            () => service.AjouterAsync(Nouvelle(telephone: "01 02 03 04 05")));
    }

    [Fact]
    public async Task AjouterAsync_refuse_un_email_invalide()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new EntrepriseService(db.UnitOfWork);

        await Assert.ThrowsAsync<DomainException>(
            () => service.AjouterAsync(Nouvelle(email: "pas-un-email")));
    }

    [Fact]
    public async Task AjouterAsync_refuse_un_num_stat_deja_utilise_sans_tenir_compte_de_la_casse()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new EntrepriseService(db.UnitOfWork);
        await service.AjouterAsync(Nouvelle(numStat: "STAT-001", numNif: "NIF-001"));

        await Assert.ThrowsAsync<DomainException>(() => service.AjouterAsync(
            Nouvelle(numStat: " stat-001 ", numNif: "NIF-002")));
    }

    [Fact]
    public async Task AjouterAsync_refuse_un_nif_deja_utilise()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new EntrepriseService(db.UnitOfWork);
        await service.AjouterAsync(Nouvelle(numStat: "STAT-001", numNif: "NIF-001"));

        await Assert.ThrowsAsync<DomainException>(() => service.AjouterAsync(
            Nouvelle(numStat: "STAT-002", numNif: "nif-001")));
    }

    [Fact]
    public async Task AjouterAsync_exige_le_num_stat_le_nif_et_la_raison_sociale()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new EntrepriseService(db.UnitOfWork);

        await Assert.ThrowsAsync<DomainException>(() => service.AjouterAsync(
            Nouvelle(numStat: "   ")));
        await Assert.ThrowsAsync<DomainException>(() => service.AjouterAsync(
            Nouvelle(numNif: "   ")));
        await Assert.ThrowsAsync<DomainException>(() => service.AjouterAsync(
            Nouvelle(raisonSociale: "   ")));
    }

    [Fact]
    public async Task ModifierAsync_refuse_de_prendre_le_num_stat_d_une_autre_entreprise()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new EntrepriseService(db.UnitOfWork);
        await service.AjouterAsync(Nouvelle(numStat: "STAT-001", numNif: "NIF-001"));
        var seconde = await service.AjouterAsync(Nouvelle(numStat: "STAT-002", numNif: "NIF-002"));

        seconde.NumStat = "STAT-001";

        await Assert.ThrowsAsync<DomainException>(() => service.ModifierAsync(seconde));
    }

    [Fact]
    public async Task RechercherAsync_trouve_par_nom_stat_nif_email_et_telephone()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new EntrepriseService(db.UnitOfWork);
        await service.AjouterAsync(Nouvelle(
            numStat: "STAT-001",
            numNif: "NIF-001",
            raisonSociale: "ACME BTP",
            email: "contact@acme.mg",
            telephone: "034 12 345 67"));

        foreach (var terme in new[] { "acme", "STAT-001", "nif-001", "contact@acme", "345 67" })
        {
            var resultats = await service.ListerAsync(terme);
            Assert.Single(resultats);
        }

        Assert.Empty(await service.ListerAsync("introuvable"));
    }

    [Fact]
    public async Task SupprimerAsync_refuse_une_entreprise_utilisee_et_indique_les_usages()
    {
        await using var db = await TestDatabase.CreateAsync();
        var entreprises = new EntrepriseService(db.UnitOfWork);
        var entreprise = await entreprises.AjouterAsync(Nouvelle());
        await SeedDossierAvecEntrepriseAsync(db, entreprise);

        var exception = await Assert.ThrowsAsync<DomainException>(
            () => entreprises.SupprimerAsync(entreprise.IdEntreprise));

        Assert.Contains("candidature", exception.Message);
        Assert.Contains("achat", exception.Message);
        Assert.NotNull(await db.Context.Entreprises.FindAsync(entreprise.IdEntreprise));
    }

    [Fact]
    public async Task SupprimerAsync_retire_une_entreprise_non_utilisee()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new EntrepriseService(db.UnitOfWork);
        var entreprise = await service.AjouterAsync(Nouvelle());

        await service.SupprimerAsync(entreprise.IdEntreprise);

        Assert.Empty(await service.ListerAsync());
    }

    /// <summary>Crée un dossier avec l'entreprise comme candidate et acheteuse.</summary>
    private static async Task SeedDossierAvecEntrepriseAsync(TestDatabase db, Entreprise entreprise)
    {
        var ppm = new PpmService(db.UnitOfWork);
        await ppm.CreerAsync(new PpmEntete
        {
            NumPPM = "PPM-ENT",
            AnneeExercice = 2026,
            AutoriteContractante = "PRMP Test",
            DateElaboration = new DateOnly(2026, 1, 1)
        });
        await ppm.AjouterDetailAsync("PPM-ENT", new PpmDetail
        {
            NumPPMDetail = "D-ENT",
            NatureMarche = NatureMarche.Travaux,
            ObjetProjet = "Objet",
            MontantEstimatif = 1_000m,
            ModePassation = ModePassation.AppelOffresOuvert
        });

        var dossier = new DossierDaoService(db.UnitOfWork);
        await dossier.CreerAsync(new DossierDao
        {
            RefDossier = "DOS-ENT",
            NumPPMDetail = "D-ENT",
            ObjetDossier = "Dossier",
            CoutCahierCharges = 10m,
            MontantCaution = 20m
        });
        await dossier.AjouterCandidatAsync("DOS-ENT", entreprise.IdEntreprise, 500m);
        await dossier.AjouterAcheteurAsync(
            "DOS-ENT", entreprise.IdEntreprise, new DateTime(2026, 1, 2));
    }
}
