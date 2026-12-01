using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SIGMPOffline.Desktop.Services;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Services.Abstractions;
using SIGMPOffline.Services.Scoping;

namespace SIGMPOffline.Desktop.ViewModels;

/// <summary>Gestion des pièces jointes conservées dans la base locale et ses sauvegardes.</summary>
public partial class DocumentsViewModel : PageViewModelBase
{
    private readonly IScopeRunner _scope;
    private readonly IDialogService _dialogues;
    private readonly IFilePickerService _fichiers;
    public ObservableCollection<string> ReferencesDisponibles { get; } = [];

    public DocumentsViewModel(IScopeRunner scope, IDialogService dialogues, IFilePickerService fichiers, ModeLectureService modeLecture)
        : base(modeLecture) => (_scope, _dialogues, _fichiers) = (scope, dialogues, fichiers);

    public override string Titre => "Documents liés";
    public IReadOnlyList<string> TypesEntite { get; } = ["PPM", "DAO", "Marché"];
    public ObservableCollection<DocumentJoint> Documents { get; } = [];
    public bool AucunDocument => Documents.Count == 0 && !string.IsNullOrWhiteSpace(Reference);

    [ObservableProperty] private string _typeEntite = "PPM";
    [ObservableProperty] private string _reference = string.Empty;
    [ObservableProperty] private string? _erreur;
    [ObservableProperty] private string? _message;

    [RelayCommand]
    public override async Task ChargerAsync()
    {
        try
        {
            EstOccupe = true; Erreur = null; Message = null;
            await ChargerReferencesAsync();
            if (string.IsNullOrWhiteSpace(Reference))
            {
                Documents.Clear();
                OnPropertyChanged(nameof(AucunDocument));
                Erreur = "Sélectionnez une référence PPM, DAO ou marché avant de lancer la recherche.";
                return;
            }

            var typeRecherche = TypeEntite;
            var referenceRecherchee = Reference.Trim();
            var liste = await _scope.ExecuterAsync<IDocumentService, IReadOnlyList<DocumentJoint>>(
                service => service.ListerAsync(typeRecherche, referenceRecherchee));
            Documents.Clear(); foreach (var document in liste) Documents.Add(document);
            OnPropertyChanged(nameof(AucunDocument));
            if (liste.Count == 0)
                Message = $"Aucun document n'est associé à {typeRecherche} « {referenceRecherchee} ».";
        }
        catch (Exception ex) { Erreur = ex.Message; }
        finally { EstOccupe = false; }
    }

    [RelayCommand]
    private async Task Ajouter()
    {
        if (!PeutModifier) return;
        if (string.IsNullOrWhiteSpace(Reference))
        {
            Erreur = "Saisissez d'abord la référence du PPM, du DAO ou du marché."; return;
        }
        var chemin = await _fichiers.ChoisirFichierAsync("Sélectionner un document à joindre");
        if (string.IsNullOrWhiteSpace(chemin)) return;
        try
        {
            EstOccupe = true; Erreur = null;
            var document = await _scope.ExecuterAsync<IDocumentService, DocumentJoint>(
                service => service.AjouterAsync(TypeEntite, Reference.Trim(), chemin));
            Message = $"Document « {document.NomFichier} » ajouté. Il sera inclus dans les sauvegardes.";
            await _dialogues.InformerAsync("Document ajouté", Message);
            await ChargerAsync();
        }
        catch (Exception ex) { Erreur = ex.Message; await _dialogues.InformerAsync("Ajout impossible", ex.Message); }
        finally { EstOccupe = false; }
    }

    [RelayCommand]
    private async Task Telecharger(DocumentJoint? document)
    {
        if (document is null) return;
        try
        {
            var chemin = await _fichiers.EnregistrerFichierAsync("Enregistrer la pièce jointe", document.NomFichier, Path.GetExtension(document.NomFichier).TrimStart('.'));
            if (string.IsNullOrWhiteSpace(chemin)) return;
            var complet = await _scope.ExecuterAsync<IDocumentService, DocumentJoint>(s => s.ObtenirAsync(document.IdDocument));
            await File.WriteAllBytesAsync(chemin, complet.Contenu);
            Message = $"Document enregistré : {chemin}";
        }
        catch (Exception ex) { Erreur = ex.Message; await _dialogues.InformerAsync("Téléchargement impossible", ex.Message); }
    }

    [RelayCommand]
    private async Task Supprimer(DocumentJoint? document)
    {
        if (!PeutModifier || document is null) return;
        if (!await _dialogues.ConfirmerAsync("Supprimer le document", $"Supprimer définitivement « {document.NomFichier} » ?")) return;
        try
        {
            EstOccupe = true;
            await _scope.ExecuterAsync<IDocumentService>(s => s.SupprimerAsync(document.IdDocument));
            await _dialogues.InformerAsync("Document supprimé", $"« {document.NomFichier} » a été supprimé.");
            await ChargerAsync();
        }
        catch (Exception ex) { Erreur = ex.Message; await _dialogues.InformerAsync("Suppression impossible", ex.Message); }
        finally { EstOccupe = false; }
    }

    partial void OnReferenceChanged(string value)
        => OnPropertyChanged(nameof(AucunDocument));

    partial void OnTypeEntiteChanged(string value)
    {
        Reference = string.Empty;
        ReferencesDisponibles.Clear();
        OnPropertyChanged(nameof(ReferencesDisponibles));
        Documents.Clear();
        OnPropertyChanged(nameof(AucunDocument));
        _ = ChargerReferencesAsync();
    }

    private async Task ChargerReferencesAsync()
    {
        // La ComboBox peut réinitialiser SelectedItem quand ItemsSource est
        // vidé. Garder la référence sélectionnée avant de reconstruire la liste.
        var referenceSelectionnee = Reference;
        try
        {
            var rapports = await _scope.ExecuterAsync<IRapportService, IReadOnlyList<SIGMPOffline.Services.Models.TableauRapport>>(
                service => service.ListerRapportsAsync());
            var rapport = TypeEntite switch
            {
                "PPM" => rapports.FirstOrDefault(r => r.Titre == "Plan de passation (PPM)"),
                "DAO" => rapports.FirstOrDefault(r => r.Titre == "Dossiers DAO"),
                "Marché" => rapports.FirstOrDefault(r => r.Titre == "Marchés et exécution"),
                _ => null
            };
            var references = rapport?.Lignes.SelectMany(ligne => TypeEntite switch
            {
                "PPM" => ligne.Take(3).Skip(1),
                _ => ligne.Take(1)
            }).Where(reference => !string.IsNullOrWhiteSpace(reference))
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(reference => reference, StringComparer.CurrentCultureIgnoreCase)
                .ToArray() ?? [];

            ReferencesDisponibles.Clear();
            foreach (var reference in references) ReferencesDisponibles.Add(reference);
            OnPropertyChanged(nameof(ReferencesDisponibles));
            Reference = ReferencesDisponibles.FirstOrDefault(
                reference => string.Equals(reference, referenceSelectionnee, StringComparison.OrdinalIgnoreCase))
                ?? string.Empty;
        }
        catch (Exception ex) { Erreur = ex.Message; }
    }
}
