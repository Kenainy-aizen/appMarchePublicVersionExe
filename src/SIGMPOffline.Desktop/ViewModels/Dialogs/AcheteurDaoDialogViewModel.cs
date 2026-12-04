using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Desktop.ViewModels.Dialogs;

/// <summary>
/// Formulaire de création / modification d'un acheteur de DAO.
/// L'entreprise est choisie dans le référentiel partagé ; elle peut être créée
/// à la volée sans quitter ce formulaire.
/// </summary>
public partial class AcheteurDaoDialogViewModel : DialogViewModelBase
{
    private readonly bool _creation;

    /// <summary>Crée le formulaire. <paramref name="existant"/> vaut <c>null</c> pour une création.</summary>
    public AcheteurDaoDialogViewModel(IReadOnlyList<Entreprise> entreprises, AcheteurDao? existant = null)
    {
        _creation = existant is null;
        Entreprises = new ObservableCollection<Entreprise>(entreprises ?? Array.Empty<Entreprise>());

        IdAcheteur = existant?.IdAcheteur ?? 0;
        _dateAchat = new DateTimeOffset(
            existant is not null && existant.DateAchat != default ? existant.DateAchat : DateTime.Today);
        _entrepriseSelectionnee = existant?.Entreprise
            ?? Entreprises.FirstOrDefault(e => e.IdEntreprise == existant?.IdEntreprise);
    }

    /// <inheritdoc />
    public override string Titre => _creation ? "Nouvel acheteur" : "Modifier l'acheteur";

    /// <summary>Identifiant (0 pour une création).</summary>
    public int IdAcheteur { get; }

    /// <summary>Entreprises disponibles dans le référentiel.</summary>
    public ObservableCollection<Entreprise> Entreprises { get; }

    /// <summary>
    /// Fabrique une nouvelle entreprise à la demande (branchée par la page).
    /// Retourne <c>null</c> si l'utilisateur annule.
    /// </summary>
    public Func<Task<Entreprise?>>? CreerEntrepriseAsync { get; set; }

    /// <summary>Vrai si la création d'une entreprise est possible depuis ce formulaire.</summary>
    public bool PeutCreerEntreprise => CreerEntrepriseAsync is not null;

    [ObservableProperty] private Entreprise? _entrepriseSelectionnee;
    [ObservableProperty] private DateTimeOffset? _dateAchat;
    [ObservableProperty] private string _rechercheEntreprise = string.Empty;
    [ObservableProperty] private string? _erreur;

    /// <summary>Entreprises correspondant au terme de recherche saisi.</summary>
    public IReadOnlyList<Entreprise> EntreprisesFiltrees
    {
        get
        {
            if (string.IsNullOrWhiteSpace(RechercheEntreprise))
            {
                return Entreprises;
            }

            var terme = RechercheEntreprise.Trim();
            var filtrees = Entreprises.Where(entreprise => Correspond(entreprise, terme)).ToList();

            // Conserve l'entreprise déjà sélectionnée même si elle ne correspond plus
            // au filtre : la liste déroulante ne doit pas perdre la sélection.
            if (EntrepriseSelectionnee is { } selectionnee
                && filtrees.All(e => e.IdEntreprise != selectionnee.IdEntreprise))
            {
                filtrees.Insert(0, selectionnee);
            }

            return filtrees;
        }
    }

    /// <summary>Numéro de statistique de l'entreprise sélectionnée.</summary>
    public string NumStatAffiche => EntrepriseSelectionnee?.NumStat ?? "—";

    /// <summary>NIF de l'entreprise sélectionnée.</summary>
    public string NumNifAffiche => EntrepriseSelectionnee?.NumNIF ?? "—";

    /// <summary>Téléphone de l'entreprise sélectionnée.</summary>
    public string TelephoneAffiche => EntrepriseSelectionnee?.Telephone ?? "—";

    /// <summary>Email de l'entreprise sélectionnée.</summary>
    public string EmailAffiche => EntrepriseSelectionnee?.Email ?? "—";

    partial void OnRechercheEntrepriseChanged(string value)
        => OnPropertyChanged(nameof(EntreprisesFiltrees));

    partial void OnEntrepriseSelectionneeChanged(Entreprise? value)
    {
        OnPropertyChanged(nameof(NumStatAffiche));
        OnPropertyChanged(nameof(NumNifAffiche));
        OnPropertyChanged(nameof(TelephoneAffiche));
        OnPropertyChanged(nameof(EmailAffiche));
    }

    /// <summary>Crée une entreprise et la sélectionne, sans fermer le formulaire.</summary>
    [RelayCommand]
    private async Task NouvelleEntreprise()
    {
        if (CreerEntrepriseAsync is null)
        {
            return;
        }

        try
        {
            var nouvelle = await CreerEntrepriseAsync();
            if (nouvelle is null)
            {
                return;
            }

            if (Entreprises.All(e => e.IdEntreprise != nouvelle.IdEntreprise))
            {
                Entreprises.Add(nouvelle);
            }

            RechercheEntreprise = string.Empty;
            EntrepriseSelectionnee = nouvelle;
            Erreur = null;
        }
        catch (Exception ex)
        {
            Erreur = ex.Message;
        }
    }

    /// <summary>Construit l'entité à partir de la saisie.</summary>
    public AcheteurDao VersEntite() => new()
    {
        IdAcheteur = IdAcheteur,
        IdEntreprise = EntrepriseSelectionnee?.IdEntreprise ?? 0,
        DateAchat = DateAchat?.DateTime ?? DateTime.Today
    };

    /// <inheritdoc />
    protected override bool ValiderSaisie()
    {
        if (EntrepriseSelectionnee is null)
        {
            Erreur = "Sélectionnez l'entreprise acheteuse (ou créez-en une).";
            return false;
        }

        Erreur = null;
        return true;
    }

    private static bool Correspond(Entreprise entreprise, string terme)
        => entreprise.RaisonSociale.Contains(terme, StringComparison.OrdinalIgnoreCase)
            || entreprise.NumStat.Contains(terme, StringComparison.OrdinalIgnoreCase)
            || entreprise.NumNIF.Contains(terme, StringComparison.OrdinalIgnoreCase)
            || (entreprise.Email?.Contains(terme, StringComparison.OrdinalIgnoreCase) ?? false)
            || (entreprise.Telephone?.Contains(terme, StringComparison.OrdinalIgnoreCase) ?? false);
}
