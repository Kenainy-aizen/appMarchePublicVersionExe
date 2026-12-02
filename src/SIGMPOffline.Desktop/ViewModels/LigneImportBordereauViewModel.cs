using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using SIGMPOffline.Desktop.Services;
using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Desktop.ViewModels;

/// <summary>Prévisualisation et validation d'une ligne importée depuis un classeur XLSX.</summary>
public partial class LigneImportBordereauViewModel : ObservableObject
{
    public LigneImportBordereauViewModel(LigneBordereauExcel ligne)
    {
        NumeroExcel = ligne.NumeroExcel;
        Libelle = ligne.Libelle;
        PrixSaisi = ligne.PrixUnitaire;
        QuantiteSaisie = ligne.Quantite;
        Unite = ligne.Unite;
        Valider();
    }

    public int NumeroExcel { get; }
    public string Libelle { get; }
    public string PrixSaisi { get; }
    public string QuantiteSaisie { get; }
    public string Unite { get; }

    [ObservableProperty] private bool _estValide;
    [ObservableProperty] private string? _erreur;
    private decimal _prixUnitaire;
    private decimal _quantite;

    public ElementMarche VersEntite()
    {
        if (!EstValide) throw new InvalidOperationException(Erreur ?? "La ligne Excel n'est pas valide.");
        return new ElementMarche
        {
            Libelle = Libelle.Trim(),
            PrixUnitaire = _prixUnitaire,
            Quantite = _quantite,
            Unite = Unite.Trim()
        };
    }

    private void Valider()
    {
        var erreurs = new List<string>();
        if (string.IsNullOrWhiteSpace(Libelle)) erreurs.Add("libellé manquant");
        else if (Libelle.Trim().Length > 500) erreurs.Add("libellé trop long (500 caractères maximum)");

        if (!TryNombre(PrixSaisi, out _prixUnitaire) || _prixUnitaire < 0)
            erreurs.Add("prix unitaire invalide ou négatif");
        if (!TryNombre(QuantiteSaisie, out _quantite) || _quantite < 0)
            erreurs.Add("quantité invalide ou négative");

        if (string.IsNullOrWhiteSpace(Unite)) erreurs.Add("unité manquante");
        else if (Unite.Trim().Length > 30) erreurs.Add("unité trop longue (30 caractères maximum)");

        Erreur = erreurs.Count == 0 ? null : string.Join(" ; ", erreurs);
        EstValide = Erreur is null;
    }

    private static bool TryNombre(string valeur, out decimal nombre)
        => decimal.TryParse(valeur, NumberStyles.Number, CultureInfo.GetCultureInfo("fr-FR"), out nombre)
            || decimal.TryParse(valeur, NumberStyles.Number, CultureInfo.InvariantCulture, out nombre);
}
