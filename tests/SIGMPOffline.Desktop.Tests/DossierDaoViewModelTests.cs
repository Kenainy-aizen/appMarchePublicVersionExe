using SIGMPOffline.Desktop.Services;
using SIGMPOffline.Desktop.Tests.Infrastructure;
using SIGMPOffline.Desktop.ViewModels;
using SIGMPOffline.Desktop.ViewModels.Dialogs;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Services.Abstractions;

namespace SIGMPOffline.Desktop.Tests;

/// <summary>Tests du lien DAO → Marché et de la navigation croisée.</summary>
public class DossierDaoViewModelTests
{
    private sealed class FakeDialogues : IDialogService
    {
        public Task<bool> AfficherAsync(DialogViewModelBase viewModel) => Task.FromResult(true);

        public Task<bool> ConfirmerAsync(string titre, string message) => Task.FromResult(true);

        public Task InformerAsync(string titre, string message) => Task.CompletedTask;
    }

    private sealed class FakeDossierService : IDossierDaoService
    {
        private readonly IReadOnlyList<DossierDao> _dossiers;

        public FakeDossierService(params DossierDao[] dossiers) => _dossiers = dossiers;

        public Task<IReadOnlyList<DossierDao>> ListerAvecDetailsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(_dossiers);

        public Task<DossierDao> ObtenirAsync(string refDossier, CancellationToken cancellationToken = default)
            => Task.FromResult(_dossiers.First(dossier => dossier.RefDossier == refDossier));

        public Task<DossierDao> CreerAsync(DossierDao dossier, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<DossierDao>> ListerAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(_dossiers);

        public Task<AcheteurDao> AjouterAcheteurAsync(string refDossier, int idEntreprise, DateTime dateAchat, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<Candidat> AjouterCandidatAsync(string refDossier, int idEntreprise, decimal montantOffre, bool estRetenu = false, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task ModifierAsync(DossierDao dossier, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task SupprimerAsync(string refDossier, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task ModifierCandidatAsync(string refDossier, Candidat candidat, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task SupprimerCandidatAsync(string refDossier, int idCandidat, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task ModifierAcheteurAsync(string refDossier, AcheteurDao acheteur, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task SupprimerAcheteurAsync(string refDossier, int idAcheteur, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<Candidat> DesignerRetenuAsync(string refDossier, int idCandidat, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private static DossierDaoViewModel Creer(params DossierDao[] dossiers)
        => new(RunnerDeTest.Creer<IDossierDaoService>(new FakeDossierService(dossiers)),
               new FakeDialogues(), new ModeLectureService());

    [Fact]
    public async Task Un_dossier_lie_a_un_marche_affiche_sa_reference()
    {
        var dossier = new DossierDao
        {
            RefDossier = "DOS-001",
            Marche = new Marche { RefMarche = "M-001" }
        };
        var vm = Creer(dossier);

        await vm.ChargerAsync();

        Assert.True(vm.AUnMarcheLie);
        Assert.Equal("M-001", vm.MarcheAffichee);
    }

    [Fact]
    public async Task Un_dossier_sans_marche_reste_non_lie()
    {
        var dossier = new DossierDao { RefDossier = "DOS-002" };
        var vm = Creer(dossier);

        await vm.ChargerAsync();

        Assert.False(vm.AUnMarcheLie);
        Assert.Equal("Aucun marché", vm.MarcheAffichee);
    }

    [Fact]
    public async Task Ouvrir_le_marche_demande_la_navigation_vers_sa_reference()
    {
        var dossier = new DossierDao
        {
            RefDossier = "DOS-003",
            Marche = new Marche { RefMarche = "M-003" }
        };
        var vm = Creer(dossier);
        await vm.ChargerAsync();

        string? demandee = null;
        vm.MarcheDemandee += (_, refMarche) => demandee = refMarche;

        vm.OuvrirMarcheCommand.Execute(null);

        Assert.Equal("M-003", demandee);
    }

    [Fact]
    public async Task OuvrirParReference_ouvre_le_bon_dossier()
    {
        var premier = new DossierDao { RefDossier = "DOS-A" };
        var second = new DossierDao { RefDossier = "DOS-B" };
        var vm = Creer(premier, second);
        await vm.ChargerAsync();

        await vm.OuvrirParReferenceAsync("DOS-B");

        Assert.True(vm.EstEnVueDetail);
        Assert.Equal("DOS-B", vm.DossierSelectionne?.RefDossier);
    }

    [Fact]
    public async Task Proposer_de_creer_le_marche_d_un_dossier_non_lie()
    {
        var dossier = new DossierDao { RefDossier = "DOS-007" };
        var vm = Creer(dossier);
        await vm.ChargerAsync();

        Assert.True(vm.PeutCreerMarche);

        string? demandee = null;
        vm.CreationMarcheDemandee += (_, refDossier) => demandee = refDossier;

        // Depuis le détail (aucun paramètre) puis depuis une ligne de la liste.
        vm.CreerMarcheCommand.Execute(null);
        Assert.Equal("DOS-007", demandee);

        demandee = null;
        vm.CreerMarcheCommand.Execute(dossier);
        Assert.Equal("DOS-007", demandee);
    }

    [Fact]
    public async Task Ne_propose_pas_de_creer_un_marche_deja_lie()
    {
        var dossier = new DossierDao
        {
            RefDossier = "DOS-008",
            Marche = new Marche { RefMarche = "M-008" }
        };
        var vm = Creer(dossier);
        await vm.ChargerAsync();

        Assert.False(vm.PeutCreerMarche);

        var demandee = false;
        vm.CreationMarcheDemandee += (_, _) => demandee = true;

        vm.CreerMarcheCommand.Execute(dossier);

        Assert.False(demandee);
    }

    [Fact]
    public async Task Cliquer_la_reference_d_une_ligne_ouvre_son_marche()
    {
        var sansMarche = new DossierDao { RefDossier = "DOS-005" };
        var avecMarche = new DossierDao
        {
            RefDossier = "DOS-006",
            Marche = new Marche { RefMarche = "M-006" }
        };
        var vm = Creer(sansMarche, avecMarche);
        await vm.ChargerAsync();

        string? demandee = null;
        vm.MarcheDemandee += (_, refMarche) => demandee = refMarche;

        // Le clic porte sur une ligne qui n'est pas celle ouverte dans le détail.
        vm.OuvrirMarcheCommand.Execute(avecMarche);

        Assert.Equal("M-006", demandee);
    }

    [Fact]
    public async Task Ouvrir_le_marche_sans_lien_ne_demande_aucune_navigation()
    {
        var dossier = new DossierDao { RefDossier = "DOS-004" };
        var vm = Creer(dossier);
        await vm.ChargerAsync();

        var demandee = false;
        vm.MarcheDemandee += (_, _) => demandee = true;

        vm.OuvrirMarcheCommand.Execute(null);

        Assert.False(demandee);
    }
}
