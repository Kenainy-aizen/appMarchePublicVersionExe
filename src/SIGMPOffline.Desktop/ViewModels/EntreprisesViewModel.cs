using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SIGMPOffline.Desktop.Services;
using SIGMPOffline.Desktop.ViewModels.Dialogs;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Services.Abstractions;
using SIGMPOffline.Services.Models;
using SIGMPOffline.Services.Scoping;

namespace SIGMPOffline.Desktop.ViewModels;

/// <summary>
/// Référentiel unique des entreprises : liste rechercheable et CRUD.
/// Les entreprises sont partagées entre les provinces.
/// </summary>
public partial class EntreprisesViewModel : PageViewModelBase
{
    private readonly IScopeRunner _scopeRunner;
    private readonly IDialogService _dialogues;

    public EntreprisesViewModel(
        IScopeRunner scopeRunner,
        IDialogService dialogues,
        ModeLectureService modeLecture)
        : base(modeLecture)
    {
        _scopeRunner = scopeRunner ?? throw new ArgumentNullException(nameof(scopeRunner));
        _dialogues = dialogues ?? throw new ArgumentNullException(nameof(dialogues));

        Entreprises.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(NombreEntreprises));
            OnPropertyChanged(nameof(NombreUtilisees));
            OnPropertyChanged(nameof(NombreResultats));
            OnPropertyChanged(nameof(EntreprisesFiltrees));
        };
    }

    /// <inheritdoc />
    public override string Titre => "Entreprises";

    /// <summary>Entreprises du référentiel avec leurs usages.</summary>
    public ObservableCollection<EntrepriseAvecUsages> Entreprises { get; } = new();

    [ObservableProperty] private string _rechercheEntreprise = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AUneEntreprise))]
    private EntrepriseAvecUsages? _entrepriseSelectionnee;

    [ObservableProperty] private string? _erreur;
    [ObservableProperty] private string? _message;

    /// <summary>Entreprises correspondant au terme de recherche.</summary>
    public IEnumerable<EntrepriseAvecUsages> EntreprisesFiltrees => Entreprises.Where(entree =>
        string.IsNullOrWhiteSpace(RechercheEntreprise)
        || entree.Entreprise.RaisonSociale.Contains(RechercheEntreprise, StringComparison.OrdinalIgnoreCase)
        || entree.Entreprise.NumStat.Contains(RechercheEntreprise, StringComparison.OrdinalIgnoreCase)
        || entree.Entreprise.NumNIF.Contains(RechercheEntreprise, StringComparison.OrdinalIgnoreCase)
        || (entree.Entreprise.Email?.Contains(RechercheEntreprise, StringComparison.OrdinalIgnoreCase) ?? false)
        || (entree.Entreprise.Telephone?.Contains(RechercheEntreprise, StringComparison.OrdinalIgnoreCase) ?? false));

    /// <summary>Nombre total d'entreprises du référentiel.</summary>
    public int NombreEntreprises => Entreprises.Count;

    /// <summary>Nombre d'entreprises correspondant à la recherche.</summary>
    public int NombreResultats => EntreprisesFiltrees.Count();

    /// <summary>Nombre d'entreprises utilisées dans au moins un dossier ou marché.</summary>
    public int NombreUtilisees => Entreprises.Count(entree => entree.Usages.EstUtilisee);

    /// <summary>Vrai si une entreprise est sélectionnée.</summary>
    public bool AUneEntreprise => EntrepriseSelectionnee is not null;

    partial void OnRechercheEntrepriseChanged(string value)
    {
        OnPropertyChanged(nameof(EntreprisesFiltrees));
        OnPropertyChanged(nameof(NombreResultats));
    }

    /// <summary>Réinitialise le filtre de recherche.</summary>
    [RelayCommand]
    private void ReinitialiserRecherche() => RechercheEntreprise = string.Empty;

    /// <inheritdoc />
    [RelayCommand]
    public override async Task ChargerAsync()
    {
        try
        {
            EstOccupe = true;
            Erreur = null;

            var idConserve = EntrepriseSelectionnee?.Entreprise.IdEntreprise;
            var liste = await _scopeRunner.ExecuterAsync<IEntrepriseService, IReadOnlyList<EntrepriseAvecUsages>>(
                service => service.ListerAvecUsagesAsync());

            Entreprises.Clear();
            foreach (var entree in liste)
            {
                Entreprises.Add(entree);
            }

            EntrepriseSelectionnee = idConserve is null
                ? Entreprises.FirstOrDefault()
                : Entreprises.FirstOrDefault(e => e.Entreprise.IdEntreprise == idConserve);
        }
        catch (Exception ex)
        {
            Erreur = ex.Message;
        }
        finally
        {
            EstOccupe = false;
        }
    }

    [RelayCommand]
    private async Task AjouterEntreprise()
    {
        if (!PeutModifier)
        {
            return;
        }

        var dialogue = new EntrepriseDialogViewModel();
        if (!await _dialogues.AfficherAsync(dialogue))
        {
            return;
        }

        var entreprise = dialogue.VersEntite();
        if (await ExecuterAsync(
                () => _scopeRunner.ExecuterAsync<IEntrepriseService, Entreprise>(
                    service => service.AjouterAsync(entreprise)),
                "L'entreprise a été ajoutée."))
        {
            await ChargerAsync();
            EntrepriseSelectionnee = Entreprises.FirstOrDefault(
                e => e.Entreprise.IdEntreprise == entreprise.IdEntreprise);
        }
    }

    [RelayCommand]
    private async Task ModifierEntreprise(EntrepriseAvecUsages? entreeSelectionnee)
    {
        if (!PeutModifier)
        {
            return;
        }

        var entree = entreeSelectionnee ?? EntrepriseSelectionnee;
        if (entree is null)
        {
            return;
        }

        var dialogue = new EntrepriseDialogViewModel(entree.Entreprise);
        if (!await _dialogues.AfficherAsync(dialogue))
        {
            return;
        }

        var entreprise = dialogue.VersEntite();
        if (await ExecuterAsync(
                () => _scopeRunner.ExecuterAsync<IEntrepriseService, Entreprise>(
                    service => service.ModifierAsync(entreprise)),
                "L'entreprise a été modifiée."))
        {
            await ChargerAsync();
            EntrepriseSelectionnee = Entreprises.FirstOrDefault(
                e => e.Entreprise.IdEntreprise == entreprise.IdEntreprise);
        }
    }

    [RelayCommand]
    private async Task SupprimerEntreprise(EntrepriseAvecUsages? entreeSelectionnee)
    {
        if (!PeutModifier)
        {
            return;
        }

        var entree = entreeSelectionnee ?? EntrepriseSelectionnee;
        if (entree is null)
        {
            return;
        }

        if (!await _dialogues.ConfirmerAsync(
                "Supprimer l'entreprise",
                $"Confirmer la suppression de l'entreprise « {entree.Entreprise.RaisonSociale} » ?"))
        {
            return;
        }

        if (await ExecuterAsync(
                () => _scopeRunner.ExecuterAsync<IEntrepriseService>(
                    service => service.SupprimerAsync(entree.Entreprise.IdEntreprise)),
                "L'entreprise a été supprimée."))
        {
            await ChargerAsync();
        }
    }

    /// <summary>Exécute une action, affiche le message de succès ou l'erreur. Retourne <c>true</c> si elle a réussi.</summary>
    private async Task<bool> ExecuterAsync(Func<Task> action, string messageSucces)
    {
        try
        {
            EstOccupe = true;
            Erreur = null;
            Message = null;

            await action();
            Message = messageSucces;
            await _dialogues.InformerAsync("Opération réussie", messageSucces);
            return true;
        }
        catch (Exception ex)
        {
            Erreur = ex.Message;
            await _dialogues.InformerAsync("Erreur", ex.Message);
            return false;
        }
        finally
        {
            EstOccupe = false;
        }
    }
}
