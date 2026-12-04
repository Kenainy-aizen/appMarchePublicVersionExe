using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SIGMPOffline.Desktop.Services;
using SIGMPOffline.Desktop.ViewModels.Dialogs;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Services.Abstractions;
using SIGMPOffline.Services.Scoping;

namespace SIGMPOffline.Desktop.ViewModels;

/// <summary>Module Marché &amp; Bordereau : CRUD des marchés et de leurs éléments.</summary>
public partial class MarcheViewModel : PageViewModelBase
{
    private readonly IScopeRunner _scopeRunner;
    private readonly IDialogService _dialogues;
    private readonly IFilePickerService _fichiers;

    // Un seul chargement de bordereau à la fois : évite deux lectures concurrentes.
    private readonly SemaphoreSlim _chargementBordereau = new(1, 1);
    private bool _chargementBordereauSuspendu;

    public MarcheViewModel(
        IScopeRunner scopeRunner,
        IDialogService dialogues,
        IFilePickerService fichiers,
        ModeLectureService modeLecture)
        : base(modeLecture)
    {
        _scopeRunner = scopeRunner ?? throw new ArgumentNullException(nameof(scopeRunner));
        _dialogues = dialogues ?? throw new ArgumentNullException(nameof(dialogues));
        _fichiers = fichiers ?? throw new ArgumentNullException(nameof(fichiers));

        ApercuImport.CollectionChanged += (_, _) => NotifierApercuImport();
        Marches.CollectionChanged += (_, _) => NotifierCompteursMarches();

        Elements.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(NombreElements));
            OnPropertyChanged(nameof(TotalBordereau));
            OnPropertyChanged(nameof(TotalBordereauAffiche));
        };
    }

    /// <inheritdoc />
    public override string Titre => "Marchés";

    /// <summary>Marchés formalisés.</summary>
    public ObservableCollection<Marche> Marches { get; } = new();

    /// <summary>Demande l'ouverture du suivi d'exécution du marché sélectionné.</summary>
    public event EventHandler<string>? SuiviDemandee;

    /// <summary>Éléments (bordereau) du marché sélectionné.</summary>
    public ObservableCollection<ElementMarche> Elements { get; } = new();

    /// <summary>Aperçu des lignes lues dans le classeur avant confirmation.</summary>
    public ObservableCollection<LigneImportBordereauViewModel> ApercuImport { get; } = new();

    [ObservableProperty] private bool _importVisible;

    public int NombreLignesImportables => ApercuImport.Count(ligne => ligne.EstValide);
    public int NombreLignesImportInvalides => ApercuImport.Count - NombreLignesImportables;

    [ObservableProperty] private string _rechercheMarche = string.Empty;
    [ObservableProperty] private string _filtreStatutMarche = "Tous";

    /// <summary>Marchés correspondant à la recherche et au statut choisi.</summary>
    public IEnumerable<Marche> MarchesFiltres => Marches.Where(marche =>
        (string.IsNullOrWhiteSpace(RechercheMarche)
            || marche.RefMarche.Contains(RechercheMarche, StringComparison.OrdinalIgnoreCase)
            || marche.ObjetMarche.Contains(RechercheMarche, StringComparison.OrdinalIgnoreCase)
            || marche.RefDossier.Contains(RechercheMarche, StringComparison.OrdinalIgnoreCase))
        && (FiltreStatutMarche == "Tous" || Libelles.Pour(marche.StatutExecution) == FiltreStatutMarche));

    public IReadOnlyList<string> StatutsMarchesDisponibles { get; } = new[] { "Tous", "Non démarré", "En cours", "Réception provisoire", "Réception définitive", "Clôturé", "Résilié", "Annulé" };

    partial void OnRechercheMarcheChanged(string value) => OnPropertyChanged(nameof(MarchesFiltres));
    partial void OnFiltreStatutMarcheChanged(string value) => OnPropertyChanged(nameof(MarchesFiltres));

    [RelayCommand]
    private void ReinitialiserFiltres()
    {
        RechercheMarche = string.Empty;
        FiltreStatutMarche = "Tous";
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AUnMarche))]
    [NotifyPropertyChangedFor(nameof(TitreDetailMarche))]
    [NotifyPropertyChangedFor(nameof(DossierAffiche))]
    [NotifyPropertyChangedFor(nameof(TitulaireAffiche))]
    [NotifyPropertyChangedFor(nameof(DelaiAffiche))]
    [NotifyPropertyChangedFor(nameof(MontantHtAffiche))]
    private Marche? _marcheSelectionne;

    /// <summary>
    /// Ligne sélectionnée dans la liste. Volontairement distincte de l'élément ouvert en détail :
    /// la liste remet sa sélection à null à chaque rafraîchissement, ce qui ne doit pas vider le détail.
    /// </summary>
    [ObservableProperty] private Marche? _marcheListeSelectionne;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AUnElement))]
    private ElementMarche? _elementSelectionne;

    /// <summary>Vrai quand l'écran « détail d'un marché » est affiché à la place de la liste.</summary>
    [ObservableProperty] private bool _estEnVueDetail;

    [ObservableProperty] private string? _erreur;
    [ObservableProperty] private string? _message;

    /// <summary>Vrai si un marché est sélectionné.</summary>
    public bool AUnMarche => MarcheSelectionne is not null;

    /// <summary>Vrai si un élément du bordereau est sélectionné.</summary>
    public bool AUnElement => ElementSelectionne is not null;

    // ---------- Chiffres de la liste des marchés ----------

    /// <summary>Nombre de marchés de la province.</summary>
    public int NombreMarches => Marches.Count;

    /// <summary>Somme des montants HT de tous les marchés.</summary>
    public decimal MontantHtTotal => Marches.Sum(marche => marche.MontantHT);

    /// <summary>Montant HT total formaté en Ariary.</summary>
    public string MontantHtTotalAffiche => $"{MontantHtTotal:N0} Ar";

    /// <summary>Nombre total d'éléments de bordereau, tous marchés confondus.</summary>
    public int NombreElementsTousMarches => Marches.Sum(marche => marche.Elements.Count);

    // ---------- Chiffres du marché ouvert ----------

    /// <summary>Nombre d'éléments du bordereau du marché ouvert.</summary>
    public int NombreElements => Elements.Count;

    /// <summary>Somme des montants des lignes du bordereau (HT).</summary>
    public decimal TotalBordereau => Elements.Sum(element => element.MontantLigne);

    /// <summary>Total du bordereau formaté en Ariary.</summary>
    public string TotalBordereauAffiche => $"{TotalBordereau:N0} Ar";

    /// <summary>Titre du marché ouvert.</summary>
    public string TitreDetailMarche
        => MarcheSelectionne is { } marche
            ? $"Marché n° {marche.RefMarche}"
            : "Marché";

    /// <summary>Dossier DAO d'origine du marché.</summary>
    public string DossierAffiche
        => MarcheSelectionne?.Dossier is { } dossier
            ? $"{dossier.RefDossier} — {dossier.ObjetDossier}"
            : "—";

    /// <summary>Titulaire du marché (acheteur DAO retenu).</summary>
    public string TitulaireAffiche
        => MarcheSelectionne?.Titulaire is { } titulaire
            ? $"{titulaire.RaisonSociale} ({titulaire.NumStat})"
            : "—";

    /// <summary>Délai d'exécution affiché.</summary>
    public string DelaiAffiche
        => $"{(MarcheSelectionne?.DelaiExecutionJours ?? 0)} jours";

    /// <summary>Montant HT formaté en Ariary.</summary>
    public string MontantHtAffiche
        => $"{(MarcheSelectionne?.MontantHT ?? 0m):N0} Ar";

    /// <inheritdoc />
    [RelayCommand]
    public override async Task ChargerAsync()
    {
        try
        {
            EstOccupe = true;
            Erreur = null;

            // On garde le marché sélectionné (s'il existe encore) après un rechargement.
            var refConservee = MarcheSelectionne?.RefMarche;

            IReadOnlyList<Marche> marches;
            await _chargementBordereau.WaitAsync();
            try
            {
                marches = await _scopeRunner.ExecuterAsync<IMarcheService, IReadOnlyList<Marche>>(
                    service => service.ListerAvecBordereauAsync());
            }
            finally
            {
                _chargementBordereau.Release();
            }

            Marches.Clear();
            foreach (var marche in marches)
            {
                Marches.Add(marche);
            }

            // Le setter déclenche normalement un chargement en tâche de fond : on le
            // suspend ici pour charger le bordereau une seule fois, de façon attendue.
            _chargementBordereauSuspendu = true;
            try
            {
                MarcheSelectionne = refConservee is null
                    ? Marches.FirstOrDefault()
                    : Marches.FirstOrDefault(m => m.RefMarche == refConservee) ?? Marches.FirstOrDefault();
            }
            finally
            {
                _chargementBordereauSuspendu = false;
            }

            if (MarcheSelectionne is null)
            {
                // Plus de marché à afficher : retour à la liste.
                EstEnVueDetail = false;
            }
            else
            {
                await ChargerElementsAsync(MarcheSelectionne.RefMarche);
            }

            NotifierCompteursMarches();
            OnPropertyChanged(nameof(MarchesFiltres));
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

    // ---------- Navigation liste <-> détail ----------

    /// <summary>« Ouvrir » : affiche le détail du marché choisi à la place de la liste.</summary>
    [RelayCommand]
    private async Task OuvrirMarche(Marche? marcheChoisi)
    {
        var marche = marcheChoisi ?? MarcheListeSelectionne;
        if (marche is null)
        {
            return;
        }

        Erreur = null;
        Message = null;

        _chargementBordereauSuspendu = true;
        try
        {
            MarcheSelectionne = marche;
        }
        finally
        {
            _chargementBordereauSuspendu = false;
        }

        EstEnVueDetail = true;
        await ChargerElementsAsync(marche.RefMarche);
    }

    /// <summary>« Retour aux marchés » : revient à la liste (rechargée pour mettre à jour les compteurs).</summary>
    [RelayCommand]
    private async Task RetourListe()
    {
        EstEnVueDetail = false;
        Erreur = null;
        Message = null;
        await ChargerAsync();
    }

    /// <summary>
    /// Ouvre le détail d'un marché depuis une autre page (navigation croisée DAO → Marché).
    /// </summary>
    public async Task OuvrirParReferenceAsync(string refMarche)
    {
        if (string.IsNullOrWhiteSpace(refMarche))
        {
            return;
        }

        var marche = TrouverMarche(refMarche);

        // La page vient généralement d'être chargée par la navigation : on ne
        // relance une lecture que si la référence n'est pas encore connue.
        if (marche is null)
        {
            await ChargerAsync();
            marche = TrouverMarche(refMarche);
        }

        if (marche is null)
        {
            Erreur = $"Le marché « {refMarche} » est introuvable.";
            return;
        }

        await OuvrirMarche(marche);
    }

    private Marche? TrouverMarche(string refMarche)
        => Marches.FirstOrDefault(
            m => string.Equals(m.RefMarche, refMarche, StringComparison.OrdinalIgnoreCase));

    /// <summary>Demande l'ouverture du module de suivi pour ce marché.</summary>
    [RelayCommand]
    private void OuvrirSuivi()
    {
        if (MarcheSelectionne is { } marche)
            SuiviDemandee?.Invoke(this, marche.RefMarche);
    }

    // ---------- Marchés ----------

    [RelayCommand]
    private Task NouveauMarche() => CreerMarcheAsync();

    /// <summary>
    /// Ouvre la création d'un marché pré-rempli avec le dossier DAO indiqué
    /// (navigation croisée « Créer le marché » depuis le module DAO).
    /// </summary>
    public async Task CreerMarchePourDossierAsync(string refDossier)
    {
        if (!PeutModifier)
        {
            await _dialogues.InformerAsync(
                "Création impossible",
                "Le compte courant ne permet pas de créer un marché.");
            return;
        }

        await CreerMarcheAsync(refDossier);
    }

    private async Task CreerMarcheAsync(string? refDossierInitial = null)
    {
        if (!PeutModifier)
        {
            return;
        }

        var dossiers = await ChargerDossiersDisponiblesAsync();
        if (dossiers.Count == 0)
        {
            await _dialogues.InformerAsync(
                "Aucun dossier disponible",
                "Tous les dossiers DAO sont déjà associés à un marché. "
                + "Créez d'abord un nouveau dossier dans le module « DAO & Attribution ».");
            return;
        }

        if (!string.IsNullOrWhiteSpace(refDossierInitial)
            && dossiers.All(d => !string.Equals(d.RefDossier, refDossierInitial, StringComparison.OrdinalIgnoreCase)))
        {
            await _dialogues.InformerAsync(
                "Marché déjà rattaché",
                $"Le dossier « {refDossierInitial} » est déjà associé à un marché.");
            return;
        }

        var titulaires = await ChargerTitulairesAsync(dossiers);
        var dialogue = new MarcheDialogViewModel(dossiers, titulaires, null, refDossierInitial);
        if (!await _dialogues.AfficherAsync(dialogue))
        {
            return;
        }

        var marche = dialogue.VersEntite();
        if (await ExecuterAsync(
                () => _scopeRunner.ExecuterAsync<IMarcheService>(
                    service => service.CreerDepuisDossierAsync(marche)),
                $"Le marché « {marche.RefMarche} » a été créé."))
        {
            await ChargerAsync();
            if (Marches.FirstOrDefault(m => m.RefMarche == marche.RefMarche) is { } cree)
            {
                MarcheSelectionne = cree;
                EstEnVueDetail = true;
            }
        }
    }

    [RelayCommand]
    private async Task ModifierMarche(Marche? marcheSelectionnee)
    {
        if (!PeutModifier)
        {
            return;
        }

        var marcheActuel = marcheSelectionnee ?? MarcheSelectionne;
        if (marcheActuel is null)
        {
            return;
        }

        var dossiers = new List<OptionDossier>
        {
            new(marcheActuel.RefDossier, LibelleDossier(marcheActuel))
        };
        var titulaires = await ChargerTitulairesAsync(dossiers);

        var dialogue = new MarcheDialogViewModel(dossiers, titulaires, marcheActuel);
        if (!await _dialogues.AfficherAsync(dialogue))
        {
            return;
        }

        var marche = dialogue.VersEntite();
        await ExecuterAsync(
            () => _scopeRunner.ExecuterAsync<IMarcheService>(service => service.ModifierAsync(marche)),
            "Le marché a été modifié.");

        await ChargerAsync();
        MarcheSelectionne = Marches.FirstOrDefault(m => m.RefMarche == marche.RefMarche);
    }

    [RelayCommand]
    private async Task SupprimerMarche(Marche? marcheSelectionnee)
    {
        if (!PeutModifier)
        {
            return;
        }

        var marcheActuel = marcheSelectionnee ?? MarcheSelectionne;
        if (marcheActuel is null)
        {
            return;
        }

        var reference = marcheActuel.RefMarche;
        var confirme = await _dialogues.ConfirmerAsync(
            "Supprimer le marché",
            $"Confirmer la suppression du marché « {reference} » "
            + "(bordereau, suivi d'exécution et avenants inclus) ?");

        if (!confirme)
        {
            return;
        }

        if (await ExecuterAsync(
                () => _scopeRunner.ExecuterAsync<IMarcheService>(
                    service => service.SupprimerAsync(reference)),
                "Le marché a été supprimé."))
        {
            // Plus rien à afficher dans le détail : retour à la liste.
            EstEnVueDetail = false;
            MarcheSelectionne = null;
            await ChargerAsync();
        }
    }

    // ---------- Bordereau ----------

    [RelayCommand]
    private async Task ChargerBordereauExcel()
    {
        if (!PeutModifier || MarcheSelectionne is null) return;

        var chemin = await _fichiers.ChoisirFichierAsync(
            "Choisir le classeur Excel du bordereau", "xlsx");
        if (string.IsNullOrWhiteSpace(chemin)) return;

        try
        {
            EstOccupe = true;
            Erreur = null;
            Message = null;
            var lignes = BordereauExcelImporter.Lire(chemin);
            ApercuImport.Clear();
            foreach (var ligne in lignes) ApercuImport.Add(new LigneImportBordereauViewModel(ligne));
            ImportVisible = true;
            Message = $"Aperçu : {ApercuImport.Count} ligne(s), {NombreLignesImportables} valide(s), {NombreLignesImportInvalides} invalide(s).";
        }
        catch (Exception ex)
        {
            ApercuImport.Clear();
            ImportVisible = false;
            Erreur = ex.Message;
            await _dialogues.InformerAsync("Lecture Excel impossible", ex.Message);
        }
        finally { EstOccupe = false; }
    }

    [RelayCommand]
    private async Task ConfirmerImportBordereau()
    {
        if (!PeutModifier || MarcheSelectionne is null) return;
        var lignesValides = ApercuImport.Where(ligne => ligne.EstValide).ToArray();
        if (lignesValides.Length == 0)
        {
            await _dialogues.InformerAsync("Aucune ligne importable", "Corrigez les erreurs indiquées dans le classeur Excel puis réessayez.");
            return;
        }

        var reference = MarcheSelectionne.RefMarche;
        var invalides = NombreLignesImportInvalides;
        var confirmer = await _dialogues.ConfirmerAsync(
            "Confirmer l'import du bordereau",
            $"Ajouter {lignesValides.Length} ligne(s) au bordereau du marché « {reference} » ?"
            + (invalides > 0 ? $"\n{invalides} ligne(s) invalide(s) seront ignorées." : string.Empty));
        if (!confirmer) return;

        EstOccupe = true;
        Erreur = null;
        Message = null;
        var ajoutees = 0;
        var erreurs = new List<string>();
        try
        {
            foreach (var ligne in lignesValides)
            {
                try
                {
                    var element = ligne.VersEntite();
                    await _scopeRunner.ExecuterAsync<IMarcheService>(
                        service => service.AjouterElementAsync(reference, element));
                    ajoutees++;
                }
                catch (Exception ex)
                {
                    erreurs.Add($"Ligne Excel {ligne.NumeroExcel} : {ex.Message}");
                }
            }

            if (ajoutees > 0) await ChargerElementsAsync(reference);
            ImportVisible = false;
            ApercuImport.Clear();
            Message = $"{ajoutees} élément(s) ajouté(s) au bordereau."
                + (invalides > 0 ? $" {invalides} ligne(s) invalide(s) ignorée(s)." : string.Empty)
                + (erreurs.Count > 0 ? $" {erreurs.Count} erreur(s) d'enregistrement." : string.Empty);
            var detailErreurs = erreurs.Count == 0 ? string.Empty : "\n\n" + string.Join("\n", erreurs.Take(10));
            await _dialogues.InformerAsync("Import terminé", Message + detailErreurs);
        }
        catch (Exception ex)
        {
            Erreur = ex.Message;
            await _dialogues.InformerAsync("Import impossible", ex.Message);
        }
        finally { EstOccupe = false; }
    }

    [RelayCommand]
    private void AnnulerImportBordereau()
    {
        ImportVisible = false;
        ApercuImport.Clear();
        Message = null;
    }

    [RelayCommand]
    private async Task ExporterBordereauExcel()
    {
        if (MarcheSelectionne is null) return;

        var reference = MarcheSelectionne.RefMarche;
        var nom = new string(reference.Where(char.IsLetterOrDigit).ToArray());
        var chemin = await _fichiers.EnregistrerFichierAsync(
            "Exporter le bordereau du marché",
            $"Bordereau-{nom}.xlsx",
            "xlsx");
        if (string.IsNullOrWhiteSpace(chemin)) return;

        try
        {
            EstOccupe = true;
            Erreur = null;
            Message = null;
            BordereauExcelExporter.Ecrire(chemin, Elements.ToArray());
            Message = $"Bordereau exporté : {chemin}";
            await _dialogues.InformerAsync("Export réussi", Message);
        }
        catch (Exception ex)
        {
            Erreur = ex.Message;
            await _dialogues.InformerAsync("Export impossible", ex.Message);
        }
        finally { EstOccupe = false; }
    }

    [RelayCommand]
    private async Task AjouterElement()
    {
        if (!PeutModifier)
        {
            return;
        }

        if (MarcheSelectionne is null)
        {
            return;
        }

        var dialogue = new ElementMarcheDialogViewModel();
        if (!await _dialogues.AfficherAsync(dialogue))
        {
            return;
        }

        var element = dialogue.VersEntite();
        var refMarche = MarcheSelectionne.RefMarche;
        await ExecuterAsync(
            () => _scopeRunner.ExecuterAsync<IMarcheService>(
                service => service.AjouterElementAsync(refMarche, element)),
            "L'élément a été ajouté au bordereau.");

        await ChargerElementsAsync(refMarche);
    }

    [RelayCommand]
    private async Task ModifierElement(ElementMarche? elementSelectionne)
    {
        if (!PeutModifier)
        {
            return;
        }

        if (MarcheSelectionne is null)
        {
            return;
        }

        var elementActuel = elementSelectionne ?? ElementSelectionne;
        if (elementActuel is null)
        {
            return;
        }

        var dialogue = new ElementMarcheDialogViewModel(elementActuel);
        if (!await _dialogues.AfficherAsync(dialogue))
        {
            return;
        }

        var element = dialogue.VersEntite();
        var refMarche = MarcheSelectionne.RefMarche;
        await ExecuterAsync(
            () => _scopeRunner.ExecuterAsync<IMarcheService>(
                service => service.ModifierElementAsync(refMarche, element)),
            "L'élément a été modifié.");

        await ChargerElementsAsync(refMarche);
    }

    [RelayCommand]
    private async Task SupprimerElement(ElementMarche? elementSelectionne)
    {
        if (!PeutModifier)
        {
            return;
        }

        if (MarcheSelectionne is null)
        {
            return;
        }

        var elementActuel = elementSelectionne ?? ElementSelectionne;
        if (elementActuel is null)
        {
            return;
        }

        var code = elementActuel.CodeElement;
        var numero = elementActuel.NumeroLigne;
        var confirme = await _dialogues.ConfirmerAsync(
            "Supprimer l'élément",
            $"Confirmer la suppression de la ligne n° {numero} du bordereau ?");

        if (!confirme)
        {
            return;
        }

        var refMarche = MarcheSelectionne.RefMarche;
        await ExecuterAsync(
            () => _scopeRunner.ExecuterAsync<IMarcheService>(
                service => service.SupprimerElementAsync(refMarche, code)),
            "L'élément a été supprimé.");

        await ChargerElementsAsync(refMarche);
    }

    [RelayCommand]
    private async Task RecalculerMontants()
    {
        if (!PeutModifier)
        {
            return;
        }

        if (MarcheSelectionne is null)
        {
            return;
        }

        var refMarche = MarcheSelectionne.RefMarche;
        await ExecuterAsync(
            () => _scopeRunner.ExecuterAsync<IMarcheService>(
                service => service.RecalculerMontantsAsync(refMarche)),
            "Le montant HT a été recalculé à partir du bordereau.");

        await ChargerAsync();
        MarcheSelectionne = Marches.FirstOrDefault(m => m.RefMarche == refMarche);
    }

    // ---------- Interne ----------

    partial void OnMarcheSelectionneChanged(Marche? value)
    {
        Elements.Clear();
        ElementSelectionne = null;

        if (value is not null && !_chargementBordereauSuspendu)
        {
            _ = ChargerElementsAsync(value.RefMarche);
        }
    }

    private async Task ChargerElementsAsync(string refMarche)
    {
        await _chargementBordereau.WaitAsync();
        try
        {
            var marche = await _scopeRunner.ExecuterAsync<IMarcheService, Marche>(
                service => service.ObtenirAsync(refMarche));
            Elements.Clear();
            var elements = marche.Elements
                // Les anciens codes gardent leur ordre relatif ; les nouvelles lignes
                // générées automatiquement sont ensuite triées par compteur.
                .OrderBy(element => element.CodeElement.StartsWith("AUTO-", StringComparison.Ordinal) ? 1 : 0)
                .ThenBy(element => element.CodeElement, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            for (var index = 0; index < elements.Length; index++)
            {
                elements[index].NumeroLigne = index + 1;
                Elements.Add(elements[index]);
            }

            ElementSelectionne = Elements.FirstOrDefault();
        }
        catch (Exception ex)
        {
            Erreur = ex.Message;
        }
        finally
        {
            _chargementBordereau.Release();
        }
    }

    /// <summary>Dossiers DAO qui ne sont pas encore rattachés à un marché.</summary>
    private async Task<IReadOnlyList<OptionDossier>> ChargerDossiersDisponiblesAsync()
    {
        var marches = await _scopeRunner.ExecuterAsync<IMarcheService, IReadOnlyList<Marche>>(
            service => service.ListerAsync());
        var dejaAssocies = marches
            .Select(m => m.RefDossier)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var tousDossiers = await _scopeRunner.ExecuterAsync<IDossierDaoService, IReadOnlyList<DossierDao>>(
            service => service.ListerAsync());

        var dossiers = new List<OptionDossier>();
        foreach (var dossier in tousDossiers)
        {
            if (dejaAssocies.Contains(dossier.RefDossier))
            {
                continue;
            }

            dossiers.Add(new OptionDossier(
                dossier.RefDossier,
                $"{dossier.RefDossier} — {dossier.ObjetDossier}"));
        }

        return dossiers;
    }

    private async Task<IReadOnlyDictionary<string, IReadOnlyList<OptionTitulaire>>> ChargerTitulairesAsync(
        IReadOnlyList<OptionDossier> dossiers)
    {
        var resultat = new Dictionary<string, IReadOnlyList<OptionTitulaire>>(StringComparer.OrdinalIgnoreCase);

        foreach (var dossier in dossiers)
        {
            var complet = await _scopeRunner.ExecuterAsync<IDossierDaoService, DossierDao>(
                service => service.ObtenirAsync(dossier.RefDossier));
            resultat[dossier.RefDossier] = complet.Acheteurs
                .Select(a => new OptionTitulaire(
                    a.IdEntreprise,
                    $"{a.Entreprise?.RaisonSociale ?? "—"} ({a.Entreprise?.NumStat ?? "—"})"))
                .ToList();
        }

        return resultat;
    }

    private static string LibelleDossier(Marche marche)
        => $"{marche.RefDossier} — {marche.ObjetMarche}";

    private void NotifierApercuImport()
    {
        OnPropertyChanged(nameof(NombreLignesImportables));
        OnPropertyChanged(nameof(NombreLignesImportInvalides));
    }

    private void NotifierCompteursMarches()
    {
        OnPropertyChanged(nameof(NombreMarches));
        OnPropertyChanged(nameof(MontantHtTotal));
        OnPropertyChanged(nameof(MontantHtTotalAffiche));
        OnPropertyChanged(nameof(NombreElementsTousMarches));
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

    /// <summary>Formate un montant pour l'affichage.</summary>
    public static string FormaterMontant(decimal montant)
        => montant.ToString("N0", CultureInfo.GetCultureInfo("fr-FR")) + " Ar";
}
