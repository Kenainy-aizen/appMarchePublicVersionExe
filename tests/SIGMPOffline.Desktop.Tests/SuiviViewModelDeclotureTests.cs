using Microsoft.Extensions.DependencyInjection;
using SIGMPOffline.Desktop.Services;
using SIGMPOffline.Desktop.Tests.Infrastructure;
using SIGMPOffline.Desktop.ViewModels;
using SIGMPOffline.Desktop.ViewModels.Dialogs;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Domain.Enums;
using SIGMPOffline.Services.Abstractions;
using SIGMPOffline.Services.Models;
using SIGMPOffline.Services.Scoping;

namespace SIGMPOffline.Desktop.Tests;

/// <summary>Tests de la déclôture dans l'écran Suivi d'exécution.</summary>
public class SuiviViewModelDeclotureTests
{
    private sealed class FakeDialogues : IDialogService
    {
        public DialogViewModelBase? DernierDialogue { get; private set; }

        public Task<bool> AfficherAsync(DialogViewModelBase viewModel)
        {
            DernierDialogue = viewModel;

            if (viewModel is DeclotureDialogViewModel dialogue
                && string.IsNullOrWhiteSpace(dialogue.Motif))
            {
                dialogue.Motif = "Correction de saisie";
            }

            return Task.FromResult(true);
        }

        public Task<bool> ConfirmerAsync(string titre, string message) => Task.FromResult(true);

        public Task InformerAsync(string titre, string message) => Task.CompletedTask;
    }

    private sealed class FakeMarcheService : IMarcheService
    {
        private readonly Marche _marche;

        public FakeMarcheService(Marche marche) => _marche = marche;

        public Task<Marche> ObtenirAsync(string refMarche, CancellationToken cancellationToken = default)
            => Task.FromResult(_marche);

        public Task<IReadOnlyList<Marche>> ListerAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Marche>>([_marche]);

        public Task<Marche> CreerDepuisDossierAsync(Marche marche, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<Marche>> ListerAvecBordereauAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<ElementMarche> AjouterElementAsync(string refMarche, ElementMarche element, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task RecalculerMontantsAsync(string refMarche, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task ModifierAsync(Marche marche, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task SupprimerAsync(string refMarche, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task ModifierElementAsync(string refMarche, ElementMarche element, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task SupprimerElementAsync(string refMarche, string codeElement, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class FakeSuiviExecutionService : ISuiviExecutionService
    {
        public FakeSuiviExecutionService(SituationMarche situation) => Situation = situation;

        public SituationMarche Situation { get; private set; }
        public string? DernierMotif { get; private set; }

        public Task<SituationMarche> ObtenirSituationAsync(
            string refMarche,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Situation);

        public Task<IReadOnlyList<SituationMarche>> ListerSituationsAsync(
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<SituationMarche>>([Situation]);

        public Task DecloturerAsync(
            string refMarche,
            string motif,
            CancellationToken cancellationToken = default)
        {
            DernierMotif = motif;
            Situation = Situation with
            {
                EstCloture = false,
                DateCloture = null,
                Statut = StatutExecution.EnCours
            };
            return Task.CompletedTask;
        }

        public Task<SuiviExecution> ObtenirOuCreerSuiviAsync(string refMarche, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task EnregistrerTefAsync(string refMarche, string refTef, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task EmettreOrdreServiceAsync(string refMarche, DateOnly dateOs, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<Avenant> AjouterAvenantAsync(string refMarche, Avenant avenant, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task ModifierAvenantAsync(string refMarche, Avenant avenant, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task SupprimerAvenantAsync(string refMarche, int idAvenant, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task EnregistrerReceptionProvisoireAsync(string refMarche, DateOnly date, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task EnregistrerReceptionDefinitiveAsync(string refMarche, DateOnly date, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task CloturerAsync(string refMarche, DateOnly dateCloture, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private static IScopeRunner CreerRunner(IMarcheService marches, ISuiviExecutionService suivi)
    {
        var services = new ServiceCollection();
        services.AddSingleton(marches);
        services.AddSingleton(suivi);
        var provider = services.BuildServiceProvider();
        return new ScopeRunner(provider.GetRequiredService<IServiceScopeFactory>());
    }

    private static async Task<(SuiviViewModel Vm, FakeSuiviExecutionService Suivi, FakeDialogues Dialogues)>
        CreerAsync(bool administrateur, bool estCloture)
    {
        var marche = new Marche
        {
            RefMarche = "M-001",
            ObjetMarche = "Réhabilitation route",
            DelaiExecutionJours = 30,
            StatutExecution = estCloture ? StatutExecution.Cloture : StatutExecution.EnCours
        };

        var situation = new SituationMarche
        {
            RefMarche = "M-001",
            ObjetMarche = "Réhabilitation route",
            EstCloture = estCloture,
            DateCloture = estCloture ? new DateOnly(2026, 6, 1) : null,
            DateOS = new DateOnly(2026, 2, 1),
            Statut = estCloture ? StatutExecution.Cloture : StatutExecution.EnCours,
            DelaiContractuelJours = 30
        };

        var suivi = new FakeSuiviExecutionService(situation);
        var dialogues = new FakeDialogues();
        var auth = new FakeAuthService
        {
            EstAdministrateur = administrateur,
            UtilisateurActif = new Utilisateur
            {
                IdUtilisateur = 1,
                NomUtilisateur = administrateur ? "admin-prmp" : "agent",
                EstAdministrateur = administrateur
            }
        };

        var vm = new SuiviViewModel(
            CreerRunner(new FakeMarcheService(marche), suivi),
            dialogues,
            new ModeLectureService(),
            auth);

        vm.Marches.Add(marche);
        await vm.OuvrirMarcheParReferenceAsync("M-001");

        return (vm, suivi, dialogues);
    }

    [Fact]
    public async Task Le_bouton_de_decloture_est_propose_seulement_a_l_administrateur_et_sur_un_marche_cloture()
    {
        var (administrateur, _, _) = await CreerAsync(administrateur: true, estCloture: true);
        var (nonAdministrateur, _, _) = await CreerAsync(administrateur: false, estCloture: true);
        var (marcheOuvert, _, _) = await CreerAsync(administrateur: true, estCloture: false);

        Assert.True(administrateur.PeutDecloturer);
        Assert.False(nonAdministrateur.PeutDecloturer);
        Assert.False(marcheOuvert.PeutDecloturer);
    }

    [Fact]
    public async Task La_decloture_rafraichit_la_situation_et_reactive_les_operations()
    {
        var (vm, suivi, dialogues) = await CreerAsync(administrateur: true, estCloture: true);

        await vm.DecloturerCommand.ExecuteAsync(null);

        Assert.IsType<DeclotureDialogViewModel>(dialogues.DernierDialogue);
        Assert.Equal("Correction de saisie", suivi.DernierMotif);
        Assert.NotNull(vm.Situation);
        Assert.False(vm.Situation!.EstCloture);
        Assert.Null(vm.Situation.DateCloture);
        Assert.True(vm.PeutModifier);
        Assert.False(vm.PeutDecloturer);
        Assert.Equal("Marché rouvert.", vm.Message);
    }

    [Fact]
    public void Le_dialogue_de_decloture_refuse_un_motif_vide()
    {
        var dialogue = new DeclotureDialogViewModel("M-001") { Motif = "   " };
        var ferme = false;
        dialogue.CloseRequested += (_, _) => ferme = true;

        dialogue.ValiderCommand.Execute(null);

        Assert.False(ferme);
        Assert.NotNull(dialogue.Erreur);
        Assert.Contains("obligatoire", dialogue.Erreur);
    }

    [Fact]
    public void Le_dialogue_de_decloture_accepte_un_motif_renseigne_et_avertit()
    {
        var dialogue = new DeclotureDialogViewModel("M-001")
        {
            Motif = "  Clôture effectuée par erreur  "
        };
        var ferme = false;
        dialogue.CloseRequested += (_, resultat) => ferme = resultat;

        dialogue.ValiderCommand.Execute(null);

        Assert.True(ferme);
        Assert.Null(dialogue.Erreur);
        Assert.Equal("Clôture effectuée par erreur", dialogue.VersMotif());
        Assert.Contains("sera annulée", dialogue.Avertissement);
    }
}
