using SIGMPOffline.Domain.Common;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Domain.Enums;
using SIGMPOffline.Services.Ppm;
using SIGMPOffline.Services.Tests.Infrastructure;

namespace SIGMPOffline.Services.Tests;

/// <summary>Tests du module PPM.</summary>
public class PpmServiceTests
{
    private static PpmEntete NouvelEntete(string num = "PPM-2026") => new()
    {
        NumPPM = num,
        AnneeExercice = 2026,
        AutoriteContractante = "PRMP Test",
        DateElaboration = new DateOnly(2026, 1, 1)
    };

    [Fact]
    public async Task CreerAsync_persiste_l_entete()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new PpmService(db.UnitOfWork);

        await service.CreerAsync(NouvelEntete());

        var liste = await service.ListerAsync(2026);
        Assert.Single(liste);
        Assert.NotNull(liste[0].DateDerniereMAJ);
    }

    [Fact]
    public async Task CreerAsync_refuse_un_numero_deja_existant()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new PpmService(db.UnitOfWork);

        await service.CreerAsync(NouvelEntete());

        await Assert.ThrowsAsync<DomainException>(() => service.CreerAsync(NouvelEntete()));
    }

    [Fact]
    public async Task ObtenirAsync_leve_si_absent()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new PpmService(db.UnitOfWork);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.ObtenirAsync("INEXISTANT"));
    }

    [Fact]
    public async Task AjouterDetailAsync_rattache_la_ligne_au_PPM()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new PpmService(db.UnitOfWork);
        await service.CreerAsync(NouvelEntete());

        await service.AjouterDetailAsync("PPM-2026", new PpmDetail
        {
            NumPPMDetail = "D-001",
            NatureMarche = NatureMarche.Fournitures,
            ObjetProjet = "Achat véhicules",
            MontantEstimatif = 250_000m,
            ModePassation = ModePassation.ConsultationPrix
        });

        var entete = await service.ObtenirAsync("PPM-2026");
        Assert.Single(entete.Details);
        Assert.Equal(250_000m, entete.Details.First().MontantEstimatif);
    }

    [Fact]
    public async Task EnregistrerMiseAJourAsync_incremente_le_compteur()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new PpmService(db.UnitOfWork);
        await service.CreerAsync(NouvelEntete());

        await service.EnregistrerMiseAJourAsync("PPM-2026");

        var entete = await service.ObtenirAsync("PPM-2026");
        Assert.Equal("1", entete.NumDerniereMAJ);
        Assert.NotNull(entete.DateDerniereMAJ);
    }

    [Fact]
    public async Task ModifierAsync_met_a_jour_les_champs()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new PpmService(db.UnitOfWork);
        await service.CreerAsync(NouvelEntete());

        var entete = await service.ObtenirAsync("PPM-2026");
        entete.AnneeExercice = 2027;
        entete.AutoriteContractante = "PRMP Modifiée";

        await service.ModifierAsync(entete);

        var relu = await service.ObtenirAsync("PPM-2026");
        Assert.Equal(2027, relu.AnneeExercice);
        Assert.Equal("PRMP Modifiée", relu.AutoriteContractante);
    }

    [Fact]
    public async Task ModifierAsync_enregistre_la_date_de_mise_a_jour_saisie()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new PpmService(db.UnitOfWork);
        await service.CreerAsync(NouvelEntete());

        var entete = await service.ObtenirAsync("PPM-2026");
        var dateSaisie = new DateTime(2026, 5, 12);
        entete.DateDerniereMAJ = dateSaisie;

        await service.ModifierAsync(entete);

        var relu = await service.ObtenirAsync("PPM-2026");
        Assert.Equal(dateSaisie, relu.DateDerniereMAJ);
    }

    [Fact]
    public async Task ModifierAsync_incremente_le_numero_quand_la_date_de_mise_a_jour_change()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new PpmService(db.UnitOfWork);
        await service.CreerAsync(NouvelEntete());
        await service.EnregistrerMiseAJourAsync("PPM-2026");

        // Instance non suivie, comme celle issue de la liste affichée.
        var entete = (await service.ListerAsync(2026))[0];
        entete.DateDerniereMAJ = DateTime.Today.AddDays(1);

        await service.ModifierAsync(entete);

        var relu = await service.ObtenirAsync("PPM-2026");
        Assert.Equal("2", relu.NumDerniereMAJ);
        Assert.Equal(DateTime.Today.AddDays(1).Date, relu.DateDerniereMAJ!.Value.Date);
    }

    [Fact]
    public async Task ModifierAsync_n_incremente_pas_si_la_date_est_inchangee()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new PpmService(db.UnitOfWork);
        await service.CreerAsync(NouvelEntete());
        await service.EnregistrerMiseAJourAsync("PPM-2026");

        var entete = (await service.ListerAsync(2026))[0];
        entete.AutoriteContractante = "PRMP Modifiée";

        await service.ModifierAsync(entete);

        var relu = await service.ObtenirAsync("PPM-2026");
        Assert.Equal("1", relu.NumDerniereMAJ);
    }

    [Fact]
    public async Task ModifierAsync_conserve_le_numero_de_mise_a_jour_existant()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new PpmService(db.UnitOfWork);
        await service.CreerAsync(NouvelEntete());
        await service.EnregistrerMiseAJourAsync("PPM-2026");

        // Instance non suivie, comme celle issue de la liste affichée.
        var entete = (await service.ListerAsync(2026))[0];
        entete.NumDerniereMAJ = null;

        await service.ModifierAsync(entete);

        var relu = await service.ObtenirAsync("PPM-2026");
        Assert.Equal("1", relu.NumDerniereMAJ);
    }

    [Fact]
    public async Task ModifierAsync_leve_si_absent()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new PpmService(db.UnitOfWork);

        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => service.ModifierAsync(NouvelEntete("INEXISTANT")));
    }

    [Fact]
    public async Task ModifierAsync_apres_ObtenirAsync_ne_provoque_pas_de_conflit_de_tracking()
    {
        // Reproduit le scénario de l'IHM : l'entité affichée est suivie par EF
        // (ObtenirAsync), puis la modification part d'une instance non suivie (liste).
        await using var db = await TestDatabase.CreateAsync();
        var service = new PpmService(db.UnitOfWork);
        await service.CreerAsync(NouvelEntete());

        _ = await service.ObtenirAsync("PPM-2026");

        var liste = await service.ListerAsync(2026);
        var copieNonSuivie = liste[0];
        copieNonSuivie.AutoriteContractante = "Nouvelle autorité";

        await service.ModifierAsync(copieNonSuivie);

        var relu = await service.ObtenirAsync("PPM-2026");
        Assert.Equal("Nouvelle autorité", relu.AutoriteContractante);
    }

    [Fact]
    public async Task ModifierDetailAsync_met_a_jour_la_ligne()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new PpmService(db.UnitOfWork);
        await service.CreerAsync(NouvelEntete());
        await service.AjouterDetailAsync("PPM-2026", new PpmDetail
        {
            NumPPMDetail = "D-001",
            ObjetProjet = "Ancien objet",
            MontantEstimatif = 100m,
            NatureMarche = NatureMarche.Services,
            ModePassation = ModePassation.ConsultationPrix
        });

        await service.ModifierDetailAsync("PPM-2026", new PpmDetail
        {
            NumPPMDetail = "D-001",
            ObjetProjet = "Nouvel objet",
            MontantEstimatif = 500m,
            NatureMarche = NatureMarche.Travaux,
            ModePassation = ModePassation.AppelOffresOuvert,
            SourceFinancement = "Bailleur"
        });

        var entete = await service.ObtenirAsync("PPM-2026");
        var ligne = Assert.Single(entete.Details);
        Assert.Equal("Nouvel objet", ligne.ObjetProjet);
        Assert.Equal(500m, ligne.MontantEstimatif);
        Assert.Equal("Bailleur", ligne.SourceFinancement);
    }

    [Fact]
    public async Task ModifierDetailAsync_leve_si_ligne_absente()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new PpmService(db.UnitOfWork);
        await service.CreerAsync(NouvelEntete());

        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => service.ModifierDetailAsync("PPM-2026", new PpmDetail { NumPPMDetail = "ABSENT" }));
    }

    [Fact]
    public async Task SupprimerDetailAsync_retire_la_ligne()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new PpmService(db.UnitOfWork);
        await service.CreerAsync(NouvelEntete());
        await service.AjouterDetailAsync("PPM-2026", new PpmDetail
        {
            NumPPMDetail = "D-001",
            ObjetProjet = "À supprimer",
            MontantEstimatif = 100m
        });

        await service.SupprimerDetailAsync("PPM-2026", "D-001");

        var entete = await service.ObtenirAsync("PPM-2026");
        Assert.Empty(entete.Details);
    }

    [Fact]
    public async Task SupprimerDetailAsync_leve_si_ligne_absente()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new PpmService(db.UnitOfWork);
        await service.CreerAsync(NouvelEntete());

        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => service.SupprimerDetailAsync("PPM-2026", "ABSENT"));
    }

    [Fact]
    public async Task ObtenirAsync_charge_les_dao_et_les_marches_des_lignes()
    {
        await using var db = await TestDatabase.CreateAsync();
        await GraphSeeder.SeedMarcheAsync(db, "M-001");
        var service = new PpmService(db.UnitOfWork);

        // Force une lecture réelle depuis la base, avec les inclusions.
        db.UnitOfWork.DetacherTout();
        var entete = await service.ObtenirAsync("PPM-M-001");
        var ligne = Assert.Single(entete.Details);

        Assert.True(ligne.EstAffecteeDao);
        Assert.True(ligne.EstDansMarche);
        Assert.Equal("DOS-M-001", ligne.ReferencesDao);
        Assert.Equal("M-001", ligne.ReferencesMarche);
    }

    [Fact]
    public async Task Une_ligne_sans_dao_reste_non_affectee()
    {
        await using var db = await TestDatabase.CreateAsync();
        var service = new PpmService(db.UnitOfWork);
        await service.CreerAsync(NouvelEntete());
        await service.AjouterDetailAsync("PPM-2026", new PpmDetail
        {
            NumPPMDetail = "D-LIBRE",
            ObjetProjet = "Ligne sans dossier",
            MontantEstimatif = 100m
        });

        db.UnitOfWork.DetacherTout();
        var entete = await service.ObtenirAsync("PPM-2026");
        var ligne = Assert.Single(entete.Details);

        Assert.False(ligne.EstAffecteeDao);
        Assert.False(ligne.EstDansMarche);
        Assert.Empty(ligne.ReferencesDao);
        Assert.Empty(ligne.ReferencesMarche);
    }
}
