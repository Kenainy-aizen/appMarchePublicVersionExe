using SIGMPOffline.Desktop.Services;
using SIGMPOffline.Desktop.ViewModels;
using SIGMPOffline.Desktop.ViewModels.Dialogs;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Services.Scoping;

namespace SIGMPOffline.Desktop.Tests;

public class MarcheNavigationTests
{
    [Fact]
    public void Ouvrir_le_suivi_emet_la_reference_du_marche_selectionne()
    {
        var vm = new MarcheViewModel(new RunnerFictif(), new DialoguesFictifs(), new FichiersFictifs(), new ModeLectureService())
        {
            MarcheSelectionne = new Marche { RefMarche = "M-2026-01" }
        };
        string? referenceDemandee = null;
        vm.SuiviDemandee += (_, reference) => referenceDemandee = reference;

        vm.OuvrirSuiviCommand.Execute(null);

        Assert.Equal("M-2026-01", referenceDemandee);
    }

    private sealed class RunnerFictif : IScopeRunner
    {
        public Task<T> ExecuterAsync<T>(Func<IServiceProvider, Task<T>> operation)
            => throw new InvalidOperationException("Service non nécessaire dans ce test.");
        public Task ExecuterAsync(Func<IServiceProvider, Task> operation)
            => throw new InvalidOperationException("Service non nécessaire dans ce test.");
        public T Executer<T>(Func<IServiceProvider, T> operation)
            => throw new InvalidOperationException("Service non nécessaire dans ce test.");
    }

    private sealed class FichiersFictifs : IFilePickerService
    {
        public Task<string?> ChoisirDossierAsync(string titre) => Task.FromResult<string?>(null);
        public Task<string?> ChoisirFichierAsync(string titre, string? extension = null) => Task.FromResult<string?>(null);
        public Task<string?> EnregistrerFichierAsync(string titre, string nomParDefaut, string extension) => Task.FromResult<string?>(null);
    }

    private sealed class DialoguesFictifs : IDialogService
    {
        public Task<bool> AfficherAsync(DialogViewModelBase viewModel) => Task.FromResult(false);
        public Task<bool> ConfirmerAsync(string titre, string message) => Task.FromResult(false);
        public Task InformerAsync(string titre, string message) => Task.CompletedTask;
    }
}
