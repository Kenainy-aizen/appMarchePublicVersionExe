using CommunityToolkit.Mvvm.ComponentModel;

namespace SIGMPOffline.Desktop.ViewModels.Dialogs;

/// <summary>
/// Confirmation de la réouverture d'un marché clôturé. Le motif saisi est obligatoire
/// et sera conservé dans l'historique des événements.
/// </summary>
public partial class DeclotureDialogViewModel : DialogViewModelBase
{
    /// <summary>Longueur maximale admise pour le motif.</summary>
    public const int LongueurMaxMotif = 500;

    /// <summary>Crée la confirmation pour le marché indiqué.</summary>
    /// <param name="refMarche">Référence du marché à rouvrir.</param>
    public DeclotureDialogViewModel(string refMarche)
    {
        ReferenceMarche = refMarche ?? throw new ArgumentNullException(nameof(refMarche));
    }

    /// <summary>Référence du marché concerné.</summary>
    public string ReferenceMarche { get; }

    /// <inheritdoc />
    public override string Titre => "Rouvrir le marché";

    /// <summary>Avertissement affiché avant la saisie du motif.</summary>
    public string Avertissement =>
        $"La clôture du marché « {ReferenceMarche} » sera annulée. "
        + "Le marché redeviendra modifiable et son statut sera recalculé à partir des dates de suivi.";

    [ObservableProperty] private string _motif = string.Empty;
    [ObservableProperty] private string? _erreur;

    /// <summary>Retourne le motif saisi, normalisé.</summary>
    public string VersMotif() => Motif.Trim();

    /// <inheritdoc />
    protected override bool ValiderSaisie()
    {
        if (string.IsNullOrWhiteSpace(Motif))
        {
            Erreur = "Le motif de la déclôture est obligatoire.";
            return false;
        }

        if (Motif.Trim().Length > LongueurMaxMotif)
        {
            Erreur = $"Le motif de la déclôture ne peut pas dépasser {LongueurMaxMotif} caractères.";
            return false;
        }

        Erreur = null;
        return true;
    }
}
