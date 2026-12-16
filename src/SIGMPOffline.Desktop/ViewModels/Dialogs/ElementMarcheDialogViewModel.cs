using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Desktop.ViewModels.Dialogs;

/// <summary>Formulaire de création / modification d'un élément du bordereau d'un marché.</summary>
public partial class ElementMarcheDialogViewModel : DialogViewModelBase
{
    private readonly bool _creation;
    private readonly string? _codeElementTechnique;

    /// <summary>Crée le formulaire. <paramref name="existant"/> vaut <c>null</c> pour une création.</summary>
    public ElementMarcheDialogViewModel(ElementMarche? existant = null)
    {
        _creation = existant is null;
        _codeElementTechnique = existant?.CodeElement;

        UnitesDisponibles = new ObservableCollection<string>(
        [
            "unité", "pièce", "lot", "forfait", "sac", "paquet", "kg", "tonne",
            "litre", "mètre", "mètre linéaire", "m²", "m³", "heure", "jour", "mois", "kilomètre"
        ]);
        var uniteExistante = existant?.Unite?.Trim();
        if (!string.IsNullOrWhiteSpace(uniteExistante) && !UnitesDisponibles.Contains(uniteExistante))
            UnitesDisponibles.Insert(0, uniteExistante);

        _libelle = existant?.Libelle ?? string.Empty;
        _prixUnitaire = existant?.PrixUnitaire ?? 0m;
        _quantite = existant?.Quantite ?? 1m;
        _unite = uniteExistante ?? "unité";
    }

    /// <inheritdoc />
    public override string Titre => _creation ? "Nouvel élément du bordereau" : "Modifier l'élément";

    public ObservableCollection<string> UnitesDisponibles { get; }

    [ObservableProperty] private string _libelle;
    [ObservableProperty] private decimal? _prixUnitaire;
    [ObservableProperty] private decimal? _quantite;
    [ObservableProperty] private string _unite;
    [ObservableProperty] private string? _erreur;

    /// <summary>Construit l'entité à partir de la saisie.</summary>
    public ElementMarche VersEntite() => new()
    {
        // L'identifiant reste interne : vide à la création (généré par le service),
        // conservé lors de la modification.
        CodeElement = _codeElementTechnique ?? string.Empty,
        Libelle = Libelle.Trim(),
        PrixUnitaire = PrixUnitaire ?? 0m,
        Quantite = Quantite ?? 0m,
        Unite = Unite.Trim()
    };

    /// <inheritdoc />
    protected override bool ValiderSaisie()
    {
        if (string.IsNullOrWhiteSpace(Libelle))
        {
            Erreur = "Le libellé de l'élément est obligatoire.";
            return false;
        }

        if (PrixUnitaire is null)
        {
            Erreur = "Le prix unitaire est obligatoire.";
            return false;
        }

        if (Quantite is null)
        {
            Erreur = "La quantité est obligatoire.";
            return false;
        }

        if (PrixUnitaire.Value < 0 || Quantite.Value < 0)
        {
            Erreur = "Le prix unitaire et la quantité ne peuvent pas être négatifs.";
            return false;
        }

        if (!UnitesDisponibles.Contains(Unite))
        {
            Erreur = "Sélectionnez une unité dans la liste.";
            return false;
        }

        Erreur = null;
        return true;
    }
}
