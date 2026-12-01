using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Microsoft.Extensions.DependencyInjection;
using SIGMPOffline.Desktop.Services;
using SIGMPOffline.Desktop.ViewModels;
using SIGMPOffline.Desktop.ViewModels.Dialogs;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Services.Abstractions;
using SIGMPOffline.Services.Models;
using SIGMPOffline.Services.Scoping;

namespace SIGMPOffline.Desktop.Tests;

public class DocumentsViewModelTests
{
    [Fact]
    public async Task Rechercher_conserve_la_reference_pendant_le_rafraichissement_des_options()
    {
        var services = new ServicesDocumentsFictifs();
        var collection = new ServiceCollection();
        collection.AddSingleton<IRapportService>(services);
        collection.AddSingleton<IDocumentService>(services);
        using var provider = collection.BuildServiceProvider();
        var runner = new ScopeRunner(provider.GetRequiredService<IServiceScopeFactory>());
        var vm = new DocumentsViewModel(runner, new DialoguesFictifs(), new FichiersFictifs(), new ModeLectureService());

        await vm.ChargerAsync(); // Charge les références disponibles.
        vm.ReferencesDisponibles.CollectionChanged += (_, args) =>
        {
            // Simule la ComboBox Avalonia qui désélectionne SelectedItem au Reset d'ItemsSource.
            if (args.Action == NotifyCollectionChangedAction.Reset) vm.Reference = string.Empty;
        };
        vm.Reference = "PPM-1";

        await vm.ChargerCommand.ExecuteAsync(null);

        Assert.Equal("PPM-1", vm.Reference);
        Assert.Equal("PPM", services.TypeRecherche);
        Assert.Equal("PPM-1", services.ReferenceRecherchee);
    }

    private sealed class ServicesDocumentsFictifs : IRapportService, IDocumentService
    {
        public string? TypeRecherche { get; private set; }
        public string? ReferenceRecherchee { get; private set; }

        public Task<IReadOnlyList<TableauRapport>> ListerRapportsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<TableauRapport>>
            ([
                new TableauRapport("Plan de passation (PPM)", ["Exercice", "N° PPM", "N° ligne"], [["2026", "PPM-1", "L-1"]]),
                new TableauRapport("Dossiers DAO", ["Référence DAO"], []),
                new TableauRapport("Marchés et exécution", ["Référence marché"], [])
            ]);

        public Task<IReadOnlyList<SyntheseAnnuelle>> ObtenirSyntheseAnnuelleAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<SyntheseAnnuelle>>([]);

        public Task<IReadOnlyList<DocumentJoint>> ListerAsync(string typeEntite, string reference, CancellationToken cancellationToken = default)
        {
            TypeRecherche = typeEntite;
            ReferenceRecherchee = reference;
            return Task.FromResult<IReadOnlyList<DocumentJoint>>([]);
        }

        public Task<DocumentJoint> AjouterAsync(string typeEntite, string reference, string cheminFichier, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();
        public Task<DocumentJoint> ObtenirAsync(int idDocument, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();
        public Task SupprimerAsync(int idDocument, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();
    }

    private sealed class DialoguesFictifs : IDialogService
    {
        public Task<bool> AfficherAsync(DialogViewModelBase viewModel) => Task.FromResult(false);
        public Task<bool> ConfirmerAsync(string titre, string message) => Task.FromResult(false);
        public Task InformerAsync(string titre, string message) => Task.CompletedTask;
    }

    private sealed class FichiersFictifs : IFilePickerService
    {
        public Task<string?> ChoisirDossierAsync(string titre) => Task.FromResult<string?>(null);
        public Task<string?> ChoisirFichierAsync(string titre, string? extension = null) => Task.FromResult<string?>(null);
        public Task<string?> EnregistrerFichierAsync(string titre, string nomParDefaut, string extension) => Task.FromResult<string?>(null);
    }
}
