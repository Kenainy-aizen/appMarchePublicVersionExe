using SIGMPOffline.Desktop.Services;
using SIGMPOffline.Desktop.Tests.Infrastructure;
using SIGMPOffline.Desktop.ViewModels;
using SIGMPOffline.Desktop.ViewModels.Dialogs;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Domain.Enums;

namespace SIGMPOffline.Desktop.Tests;

/// <summary>Tests de la recherche dans le détail d'un plan de passation.</summary>
public class PpmViewModelTests
{
    private sealed class FakeDialogues : IDialogService
    {
        public Task<bool> AfficherAsync(DialogViewModelBase viewModel) => Task.FromResult(true);

        public Task<bool> ConfirmerAsync(string titre, string message) => Task.FromResult(true);

        public Task InformerAsync(string titre, string message) => Task.CompletedTask;
    }

    private sealed class ServiceInutilise;

    private static PpmViewModel Creer()
        => new(RunnerDeTest.Creer(new ServiceInutilise()), new FakeDialogues(), new ModeLectureService());

    [Fact]
    public void Recherche_detail_filtre_les_lignes_du_plan()
    {
        var vm = Creer();
        vm.Details.Add(new PpmDetail
        {
            NumPPMDetail = "2026-001",
            ObjetProjet = "Construction d'une école",
            NatureMarche = NatureMarche.Travaux,
            ModePassation = ModePassation.AppelOffresOuvert,
            SourceFinancement = "Budget national",
            MontantEstimatif = 1_500_000m
        });
        vm.Details.Add(new PpmDetail
        {
            NumPPMDetail = "2026-002",
            ObjetProjet = "Achat de fournitures",
            NatureMarche = NatureMarche.Fournitures,
            ModePassation = ModePassation.ConsultationPrix,
            SourceFinancement = "Bailleur",
            MontantEstimatif = 800_000m
        });

        vm.RechercheDetail = "école";
        Assert.Single(vm.DetailsFiltres);
        Assert.Equal("2026-001", vm.DetailsFiltres[0].NumPPMDetail);
        Assert.Equal(1, vm.NombreLignesFiltrees);
        Assert.False(vm.AucunResultatDetail);

        vm.RechercheDetail = "fournitures";
        Assert.Single(vm.DetailsFiltres);
        Assert.Equal("2026-002", vm.DetailsFiltres[0].NumPPMDetail);

        vm.RechercheDetail = "1500000";
        Assert.Single(vm.DetailsFiltres);

        vm.RechercheDetail = "introuvable";
        Assert.Empty(vm.DetailsFiltres);
        Assert.True(vm.AucunResultatDetail);

        vm.ReinitialiserRechercheDetailCommand.Execute(null);
        Assert.Equal(2, vm.DetailsFiltres.Count);
        Assert.False(vm.AucunResultatDetail);
    }

    [Fact]
    public void Recherche_detail_trouve_les_references_dao_et_marche()
    {
        var vm = Creer();
        var detail = new PpmDetail
        {
            NumPPMDetail = "2026-010",
            ObjetProjet = "Travaux divers",
            MontantEstimatif = 500_000m
        };
        detail.Dossiers.Add(new DossierDao
        {
            RefDossier = "DOS-2026-010",
            Marche = new Marche { RefMarche = "M-2026-010" }
        });
        vm.Details.Add(detail);

        vm.RechercheDetail = "DOS-2026-010";
        Assert.Single(vm.DetailsFiltres);

        vm.RechercheDetail = "M-2026-010";
        Assert.Single(vm.DetailsFiltres);

        Assert.True(detail.EstAffecteeDao);
        Assert.True(detail.EstDansMarche);
        Assert.Equal("DOS-2026-010", detail.ReferencesDao);
        Assert.Equal("M-2026-010", detail.ReferencesMarche);
    }

    [Fact]
    public void Les_badges_d_affectation_demandent_la_bonne_navigation()
    {
        var vm = Creer();
        var dossier = new DossierDao
        {
            RefDossier = "DOS-020",
            Marche = new Marche { RefMarche = "M-020" }
        };

        string? dossierDemande = null;
        string? marcheDemandee = null;
        vm.DossierDemande += (_, refDossier) => dossierDemande = refDossier;
        vm.MarcheDemandee += (_, refMarche) => marcheDemandee = refMarche;

        vm.OuvrirDossierCommand.Execute(dossier);
        vm.OuvrirMarcheCommand.Execute(dossier);

        Assert.Equal("DOS-020", dossierDemande);
        Assert.Equal("M-020", marcheDemandee);
    }

    [Fact]
    public void Les_propositions_de_creation_demandent_le_bon_element()
    {
        var vm = Creer();
        var ligne = new PpmDetail { NumPPMDetail = "2026-021", ObjetProjet = "Étude" };
        var dossierSansMarche = new DossierDao { RefDossier = "DOS-021" };

        string? ligneDemandee = null;
        string? dossierDemande = null;
        vm.CreationDossierDemandee += (_, numDetail) => ligneDemandee = numDetail;
        vm.CreationMarcheDemandee += (_, refDossier) => dossierDemande = refDossier;

        vm.CreerDossierCommand.Execute(ligne);
        vm.CreerMarcheCommand.Execute(dossierSansMarche);

        Assert.Equal("2026-021", ligneDemandee);
        Assert.Equal("DOS-021", dossierDemande);

        // Un dossier déjà lié à un marché ne propose pas de nouvelle création.
        dossierDemande = null;
        vm.CreerMarcheCommand.Execute(new DossierDao
        {
            RefDossier = "DOS-022",
            Marche = new Marche { RefMarche = "M-022" }
        });
        Assert.Null(dossierDemande);
    }
}
