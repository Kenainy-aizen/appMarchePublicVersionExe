using CommunityToolkit.Mvvm.ComponentModel;
using SIGMPOffline.Domain.Common;
using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Desktop.ViewModels.Dialogs;

/// <summary>Formulaire de création / modification d'une entreprise du référentiel.</summary>
public partial class EntrepriseDialogViewModel : DialogViewModelBase
{
    private readonly bool _creation;

    /// <summary>Crée le formulaire. <paramref name="existant"/> vaut <c>null</c> pour une création.</summary>
    public EntrepriseDialogViewModel(Entreprise? existant = null)
    {
        // Un modèle sans identifiant correspond à une création (réouverture après
        // une erreur de validation métier, par exemple).
        _creation = existant is null || existant.IdEntreprise == 0;

        IdEntreprise = existant?.IdEntreprise ?? 0;
        _numStat = existant?.NumStat ?? string.Empty;
        _numNif = existant?.NumNIF ?? string.Empty;
        _raisonSociale = existant?.RaisonSociale ?? string.Empty;
        _adresse = existant?.Adresse;
        _telephone = existant?.Telephone;
        _email = existant?.Email;
    }

    /// <inheritdoc />
    public override string Titre => _creation ? "Nouvelle entreprise" : "Modifier l'entreprise";

    /// <summary>Identifiant (0 pour une création).</summary>
    public int IdEntreprise { get; }

    [ObservableProperty] private string _numStat;
    [ObservableProperty] private string _numNif;
    [ObservableProperty] private string _raisonSociale;
    [ObservableProperty] private string? _adresse;
    [ObservableProperty] private string? _telephone;
    [ObservableProperty] private string? _email;
    [ObservableProperty] private string? _erreur;

    /// <summary>Construit l'entité à partir de la saisie.</summary>
    public Entreprise VersEntite() => new()
    {
        IdEntreprise = IdEntreprise,
        NumStat = ReglesEntreprise.NormaliserNumStat(NumStat),
        NumNIF = ReglesEntreprise.NormaliserNumNif(NumNif),
        RaisonSociale = (RaisonSociale ?? string.Empty).Trim(),
        Adresse = ReglesEntreprise.NormaliserTexteFacultatif(Adresse),
        Telephone = ReglesEntreprise.NormaliserTelephone(Telephone),
        Email = ReglesEntreprise.NormaliserEmail(Email)
    };

    /// <inheritdoc />
    protected override bool ValiderSaisie()
    {
        if (string.IsNullOrWhiteSpace(NumStat))
        {
            Erreur = "Le numéro de statistique (NumStat) est obligatoire.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(NumNif))
        {
            Erreur = "Le numéro d'identification fiscale (NIF) est obligatoire.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(RaisonSociale))
        {
            Erreur = "La raison sociale de l'entreprise est obligatoire.";
            return false;
        }

        if (!ReglesEntreprise.EstEmailValide(Email))
        {
            Erreur = "L'adresse email n'est pas valide.";
            return false;
        }

        if (!ReglesEntreprise.EstTelephoneValide(Telephone))
        {
            Erreur = "Le numéro de téléphone n'est pas un numéro malgache valide. "
                + "Exemples : 034 12 345 67, 0341234567, +261 34 12 345 67.";
            return false;
        }

        if (NumStat.Trim().Length > 50 || NumNif.Trim().Length > 50)
        {
            Erreur = "Le numéro de statistique et le NIF ne peuvent pas dépasser 50 caractères.";
            return false;
        }

        if (RaisonSociale.Trim().Length > 200)
        {
            Erreur = "La raison sociale ne peut pas dépasser 200 caractères.";
            return false;
        }

        if (Adresse is { Length: > 300 })
        {
            Erreur = "L'adresse ne peut pas dépasser 300 caractères.";
            return false;
        }

        Erreur = null;
        return true;
    }
}
