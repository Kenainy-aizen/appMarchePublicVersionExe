using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SIGMPOffline.Desktop.Services;
using SIGMPOffline.Desktop.ViewModels.Dialogs;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Services.Abstractions;
using SIGMPOffline.Services.Scoping;

namespace SIGMPOffline.Desktop.ViewModels;

/// <summary>
/// Module PPM : deux écrans dans la même page.
/// 1. La liste des plans (en-têtes) avec Ouvrir / Modifier / Supprimer ;
/// 2. le détail d'un plan (ses lignes), affiché seulement après « Ouvrir ».
/// </summary>
public partial class PpmViewModel : PageViewModelBase
{
    private readonly IScopeRunner _scopeRunner;
    private readonly IDialogService _dialogues;
    private readonly IFilePickerService? _fichiers;
    private readonly IAuthService? _auth;

    // Un seul chargement de détail à la fois : évite deux lectures concurrentes.
    private readonly SemaphoreSlim _chargementDetails = new(1, 1);
    private bool _chargementDetailsSuspendu;

    /// <param name="fichiers">Boîte « Enregistrer sous » pour l'export PDF (fournie par l'injection de dépendances).</param>
    /// <param name="auth">Session courante, pour imprimer le nom de la PRMP sur le PDF (fournie par l'injection de dépendances).</param>
    public PpmViewModel(
        IScopeRunner scopeRunner,
        IDialogService dialogues,
        ModeLectureService modeLecture,
        IFilePickerService? fichiers = null,
        IAuthService? auth = null)
        : base(modeLecture)
    {
        _scopeRunner = scopeRunner ?? throw new ArgumentNullException(nameof(scopeRunner));
        _dialogues = dialogues ?? throw new ArgumentNullException(nameof(dialogues));
        _fichiers = fichiers;
        _auth = auth;

        Entetes.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(NombrePlans));
            OnPropertyChanged(nameof(NombreLignesTousPlans));
            OnPropertyChanged(nameof(MontantTousPlansAffiche));
        };

        Details.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(NombreLignesAffiche));
            OnPropertyChanged(nameof(MontantTotalPlan));
            OnPropertyChanged(nameof(MontantTotalAffiche));
            OnPropertyChanged(nameof(DetailsFiltres));
            OnPropertyChanged(nameof(NombreLignesFiltrees));
            OnPropertyChanged(nameof(AucunResultatDetail));
        };
    }

    /// <inheritdoc />
    public override string Titre => "Plan de Passation des Marchés";

    /// <summary>En-têtes de PPM.</summary>
    public ObservableCollection<PpmEntete> Entetes { get; } = new();

    /// <summary>Lignes du PPM sélectionné.</summary>
    public ObservableCollection<PpmDetail> Details { get; } = new();

    /// <summary>Demande l'ouverture d'un dossier DAO depuis une ligne du PPM.</summary>
    public event EventHandler<string>? DossierDemande;

    /// <summary>Demande l'ouverture d'un marché depuis une ligne du PPM.</summary>
    public event EventHandler<string>? MarcheDemandee;

    /// <summary>Demande la création d'un dossier DAO pour une ligne du PPM.</summary>
    public event EventHandler<string>? CreationDossierDemandee;

    /// <summary>Demande la création d'un marché pour un dossier DAO.</summary>
    public event EventHandler<string>? CreationMarcheDemandee;

    [ObservableProperty] private string _recherchePpm = string.Empty;
    [ObservableProperty] private string _exerciceFiltre = "Tous";

    /// <summary>Recherche appliquée aux lignes du plan ouvert.</summary>
    [ObservableProperty] private string _rechercheDetail = string.Empty;

    /// <summary>Plans correspondant à la recherche et à l'exercice sélectionné.</summary>
    public IEnumerable<PpmEntete> EntetesFiltres => Entetes.Where(entete =>
        (string.IsNullOrWhiteSpace(RecherchePpm)
            || entete.NumPPM.Contains(RecherchePpm, StringComparison.OrdinalIgnoreCase)
            || entete.AutoriteContractante.Contains(RecherchePpm, StringComparison.OrdinalIgnoreCase))
        && (ExerciceFiltre == "Tous" || entete.AnneeExercice.ToString() == ExerciceFiltre));

    public IReadOnlyList<string> ExercicesDisponibles
        => new[] { "Tous" }
            .Concat(Entetes.Select(entete => entete.AnneeExercice.ToString()).Distinct().OrderByDescending(annee => annee))
            .ToArray();

    partial void OnRecherchePpmChanged(string value) => OnPropertyChanged(nameof(EntetesFiltres));
    partial void OnExerciceFiltreChanged(string value) => OnPropertyChanged(nameof(EntetesFiltres));

    partial void OnRechercheDetailChanged(string value)
    {
        OnPropertyChanged(nameof(DetailsFiltres));
        OnPropertyChanged(nameof(NombreLignesFiltrees));
        OnPropertyChanged(nameof(AucunResultatDetail));
    }

    [RelayCommand]
    private void ReinitialiserFiltres()
    {
        RecherchePpm = string.Empty;
        ExerciceFiltre = "Tous";
    }

    [RelayCommand]
    private void ReinitialiserRechercheDetail() => RechercheDetail = string.Empty;

    /// <summary>
    /// Ligne sélectionnée dans la liste. Volontairement distincte de l'élément ouvert en détail :
    /// la liste remet sa sélection à null à chaque rafraîchissement, ce qui ne doit pas vider le détail.
    /// </summary>
    [ObservableProperty] private PpmEntete? _enteteListeSelectionne;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AUnEntete))]
    [NotifyPropertyChangedFor(nameof(TitreDetailPpm))]
    [NotifyPropertyChangedFor(nameof(DerniereMiseAJourAffichee))]
    private PpmEntete? _enteteSelectionne;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AUnDetail))]
    private PpmDetail? _detailSelectionne;

    /// <summary>Vrai quand l'écran « détail d'un plan » est affiché à la place de la liste des plans.</summary>
    [ObservableProperty] private bool _estEnVueDetail;

    [ObservableProperty] private string? _erreur;
    [ObservableProperty] private string? _message;

    // ---------- Chiffres de la liste des plans ----------

    /// <summary>Nombre de plans de la province.</summary>
    public int NombrePlans => Entetes.Count;

    /// <summary>Nombre total de lignes, tous plans confondus.</summary>
    public int NombreLignesTousPlans => Entetes.Sum(entete => entete.Details.Count);

    /// <summary>Montant estimatif de tous les plans, formaté en Ariary.</summary>
    public string MontantTousPlansAffiche
        => $"{Entetes.Sum(entete => entete.Details.Sum(detail => detail.MontantEstimatif)):N0} Ar";

    // ---------- Chiffres du plan ouvert ----------

    /// <summary>Nombre de lignes du plan sélectionné.</summary>
    public int NombreLignesAffiche => Details.Count;

    /// <summary>Somme des montants estimatifs du plan sélectionné.</summary>
    public decimal MontantTotalPlan => Details.Sum(detail => detail.MontantEstimatif);

    /// <summary>Montant total formaté en Ariary.</summary>
    public string MontantTotalAffiche => $"{MontantTotalPlan:N0} Ar";

    /// <summary>Lignes du plan correspondant à la recherche du détail.</summary>
    public IReadOnlyList<PpmDetail> DetailsFiltres
    {
        get
        {
            var recherche = RechercheDetail.Trim();
            return recherche.Length == 0
                ? Details.ToArray()
                : Details.Where(detail => Correspond(detail, recherche)).ToArray();
        }
    }

    /// <summary>Nombre de lignes affichées après filtrage.</summary>
    public int NombreLignesFiltrees => DetailsFiltres.Count;

    /// <summary>Vrai si le plan contient des lignes mais qu'aucune ne correspond à la recherche.</summary>
    public bool AucunResultatDetail => Details.Count > 0 && DetailsFiltres.Count == 0;

    /// <summary>Titre complet du plan sélectionné.</summary>
    public string TitreDetailPpm
        => EnteteSelectionne is { } entete
            ? $"Plan de passation n° {entete.NumPPM} — exercice {entete.AnneeExercice}"
            : "Plan de passation";

    /// <summary>Dernière mise à jour avec numéro lisible.</summary>
    public string DerniereMiseAJourAffichee
        => EnteteSelectionne?.DateDerniereMAJ is DateTime date
            ? string.IsNullOrWhiteSpace(EnteteSelectionne.NumDerniereMAJ)
                ? date.ToString("dd/MM/yyyy")
                : $"{date:dd/MM/yyyy} — MAJ n° {EnteteSelectionne.NumDerniereMAJ}"
            : "—";

    /// <summary>Vrai si un en-tête est sélectionné.</summary>
    public bool AUnEntete => EnteteSelectionne is not null;

    /// <summary>Vrai si une ligne de détail est sélectionnée.</summary>
    public bool AUnDetail => DetailSelectionne is not null;

    /// <inheritdoc />
    [RelayCommand]
    public override async Task ChargerAsync()
    {
        try
        {
            EstOccupe = true;
            Erreur = null;

            // On garde le plan sélectionné (s'il existe encore) après un rechargement.
            var numConserve = EnteteSelectionne?.NumPPM;

            IReadOnlyList<PpmEntete> entetes;
            await _chargementDetails.WaitAsync();
            try
            {
                entetes = await _scopeRunner.ExecuterAsync<IPpmService, IReadOnlyList<PpmEntete>>(
                    service => service.ListerAsync());
            }
            finally
            {
                _chargementDetails.Release();
            }

            Entetes.Clear();
            foreach (var entete in entetes)
            {
                Entetes.Add(entete);
            }
            OnPropertyChanged(nameof(ExercicesDisponibles));

            // Le setter déclenche normalement un chargement en tâche de fond : on le
            // suspend ici pour charger les lignes une seule fois, de façon attendue.
            _chargementDetailsSuspendu = true;
            try
            {
                EnteteSelectionne = numConserve is null
                    ? null
                    : Entetes.FirstOrDefault(e => e.NumPPM == numConserve);
            }
            finally
            {
                _chargementDetailsSuspendu = false;
            }

            if (EnteteSelectionne is null)
            {
                // Le plan affiché n'existe plus : retour à la liste.
                EstEnVueDetail = false;
            }
            else
            {
                await ChargerDetailsAsync(EnteteSelectionne.NumPPM);
            }

            OnPropertyChanged(nameof(EntetesFiltres));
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

    /// <summary>« Ouvrir » : affiche le détail du plan choisi à la place de la liste.</summary>
    [RelayCommand]
    private async Task OuvrirPpm(PpmEntete? enteteChoisi)
    {
        var entete = enteteChoisi ?? EnteteListeSelectionne;
        if (entete is null)
        {
            return;
        }

        Erreur = null;
        Message = null;
        RechercheDetail = string.Empty;

        _chargementDetailsSuspendu = true;
        try
        {
            EnteteSelectionne = entete;
        }
        finally
        {
            _chargementDetailsSuspendu = false;
        }

        EstEnVueDetail = true;
        await ChargerDetailsAsync(entete.NumPPM);
    }

    /// <summary>« Retour aux plans » : revient à la liste (rechargée pour mettre à jour totaux et dates).</summary>
    [RelayCommand]
    private async Task RetourListe()
    {
        EstEnVueDetail = false;
        Erreur = null;
        Message = null;
        await ChargerAsync();
    }

    // ---------- Navigation croisée PPM → DAO / Marché ----------

    /// <summary>Ouvre le dossier DAO cliqué dans la colonne « Affectation ».</summary>
    [RelayCommand]
    private void OuvrirDossier(DossierDao? dossier)
    {
        if (dossier is null)
        {
            return;
        }

        DossierDemande?.Invoke(this, dossier.RefDossier);
    }

    /// <summary>Ouvre le marché cliqué dans la colonne « Affectation ».</summary>
    [RelayCommand]
    private void OuvrirMarche(DossierDao? dossier)
    {
        if (dossier?.Marche is not { } marche)
        {
            return;
        }

        MarcheDemandee?.Invoke(this, marche.RefMarche);
    }

    /// <summary>Propose de créer un dossier DAO pour une ligne non affectée.</summary>
    [RelayCommand]
    private void CreerDossier(PpmDetail? detail)
    {
        if (detail is null)
        {
            return;
        }

        CreationDossierDemandee?.Invoke(this, detail.NumPPMDetail);
    }

    /// <summary>Propose de créer le marché d'un dossier DAO qui n'en a pas encore.</summary>
    [RelayCommand]
    private void CreerMarche(DossierDao? dossier)
    {
        if (dossier is null || dossier.Marche is not null)
        {
            return;
        }

        CreationMarcheDemandee?.Invoke(this, dossier.RefDossier);
    }

    // ---------- En-tête ----------

    [RelayCommand]
    private async Task NouveauPpm()
    {
        if (!PeutModifier)
        {
            return;
        }

        var dialogue = new PpmEnteteDialogViewModel();
        if (!await _dialogues.AfficherAsync(dialogue))
        {
            return;
        }

        var entete = dialogue.VersEntite();
        var cree = await ExecuterAsync(
            () => _scopeRunner.ExecuterAsync<IPpmService>(service => service.CreerAsync(entete)),
            $"Le PPM « {entete.NumPPM} » a été créé.");

        if (cree)
        {
            await ChargerAsync();
            EnteteSelectionne = Entetes.FirstOrDefault(e => e.NumPPM == entete.NumPPM);
        }
    }

    [RelayCommand]
    private async Task ModifierPpm(PpmEntete? enteteChoisi)
    {
        if (!PeutModifier)
        {
            return;
        }

        var enteteActuelle = enteteChoisi ?? EnteteSelectionne;
        if (enteteActuelle is null)
        {
            return;
        }

        var dialogue = new PpmEnteteDialogViewModel(enteteActuelle);
        if (!await _dialogues.AfficherAsync(dialogue))
        {
            return;
        }

        var entete = dialogue.VersEntite();
        var modifie = await ExecuterAsync(
            () => _scopeRunner.ExecuterAsync<IPpmService>(service => service.ModifierAsync(entete)),
            "Le PPM a été modifié.");

        if (modifie)
        {
            // Dans la vue détail on reste sur le même plan ; depuis la liste, on le sélectionne.
            await ChargerAsync();
            EnteteSelectionne = Entetes.FirstOrDefault(e => e.NumPPM == entete.NumPPM);
        }
    }

    [RelayCommand]
    private async Task SupprimerPpm(PpmEntete? enteteChoisi)
    {
        if (!PeutModifier)
        {
            return;
        }

        var enteteActuelle = enteteChoisi ?? EnteteSelectionne;
        if (enteteActuelle is null)
        {
            return;
        }

        var numPpm = enteteActuelle.NumPPM;
        var confirme = await _dialogues.ConfirmerAsync(
            "Supprimer le PPM",
            $"Confirmer la suppression du PPM « {numPpm} » et de toutes ses lignes ?");

        if (!confirme)
        {
            return;
        }

        var supprime = await ExecuterAsync(
            () => _scopeRunner.ExecuterAsync<IPpmService>(service => service.SupprimerAsync(numPpm)),
            "Le PPM a été supprimé.");
        if (supprime)
        {
            // Plus rien à afficher dans le détail : retour à la liste.
            EstEnVueDetail = false;
            EnteteSelectionne = null;
            await ChargerAsync();
        }
    }

    // ---------- Export PDF ----------

    /// <summary>Exporte le plan ouvert (en-tête et toutes ses lignes) au format PDF.</summary>
    [RelayCommand]
    private async Task ExporterPdf()
    {
        if (EnteteSelectionne is not { } entete || _fichiers is null)
        {
            return;
        }

        var nomFichier = new string(entete.NumPPM.Where(char.IsLetterOrDigit).ToArray());
        var chemin = await _fichiers.EnregistrerFichierAsync(
            "Exporter le plan de passation en PDF",
            $"PPM-{nomFichier}.pdf",
            "pdf");
        if (string.IsNullOrWhiteSpace(chemin))
        {
            return;
        }

        try
        {
            EstOccupe = true;
            Erreur = null;
            Message = null;

            var lignes = Details.ToArray();
            var nomPrmp = _auth?.Configuration?.NomProprietairePRMP;
            await Task.Run(() => PpmPdfExporter.Ecrire(chemin, entete, lignes, nomPrmp));

            Message = $"Plan exporté en PDF : {chemin}";
            await _dialogues.InformerAsync("Export réussi", Message);
        }
        catch (Exception ex)
        {
            Erreur = ex.Message;
            await _dialogues.InformerAsync("Export impossible", ex.Message);
        }
        finally
        {
            EstOccupe = false;
        }
    }

    // ---------- Mise à jour et lignes de détail ----------

    [RelayCommand]
    private async Task EnregistrerMiseAJour()
    {
        if (!PeutModifier)
        {
            return;
        }

        if (EnteteSelectionne is null)
        {
            return;
        }

        var confirme = await _dialogues.ConfirmerAsync(
            "Enregistrer une mise à jour",
            "Confirmer l'enregistrement d'une mise à jour à la date du jour ?");
        if (!confirme)
        {
            return;
        }

        var numPpm = EnteteSelectionne.NumPPM;
        if (await ExecuterAsync(
                () => _scopeRunner.ExecuterAsync<IPpmService>(
                    service => service.EnregistrerMiseAJourAsync(numPpm)),
                "Mise à jour enregistrée."))
        {
            await ChargerAsync();
        }
    }

    [RelayCommand]
    private async Task AjouterDetail()
    {
        if (!PeutModifier)
        {
            return;
        }

        if (EnteteSelectionne is null)
        {
            return;
        }

        var dialogue = new PpmDetailDialogViewModel();
        if (!await _dialogues.AfficherAsync(dialogue))
        {
            return;
        }

        var numPpm = EnteteSelectionne.NumPPM;
        var detail = dialogue.VersEntite();
        if (await ExecuterAsync(
                () => _scopeRunner.ExecuterAsync<IPpmService>(
                    service => service.AjouterDetailAsync(numPpm, detail)),
                "La ligne a été ajoutée."))
        {
            await ChargerAsync();
        }
    }

    [RelayCommand]
    private async Task ModifierDetail(PpmDetail? ligneChoisie)
    {
        if (!PeutModifier)
        {
            return;
        }

        if (EnteteSelectionne is null)
        {
            return;
        }

        var ligneActuelle = ligneChoisie ?? DetailSelectionne;
        if (ligneActuelle is null)
        {
            return;
        }

        var dialogue = new PpmDetailDialogViewModel(ligneActuelle);
        if (!await _dialogues.AfficherAsync(dialogue))
        {
            return;
        }

        var numPpm = EnteteSelectionne.NumPPM;
        var detail = dialogue.VersEntite();
        if (await ExecuterAsync(
                () => _scopeRunner.ExecuterAsync<IPpmService>(
                    service => service.ModifierDetailAsync(numPpm, detail)),
                "La ligne a été modifiée."))
        {
            await ChargerAsync();
        }
    }

    [RelayCommand]
    private async Task SupprimerDetail(PpmDetail? ligneChoisie)
    {
        if (!PeutModifier)
        {
            return;
        }

        if (EnteteSelectionne is null)
        {
            return;
        }

        var ligneActuelle = ligneChoisie ?? DetailSelectionne;
        if (ligneActuelle is null)
        {
            return;
        }

        var numPpm = EnteteSelectionne.NumPPM;
        var numDetail = ligneActuelle.NumPPMDetail;
        var confirme = await _dialogues.ConfirmerAsync(
            "Supprimer la ligne",
            $"Confirmer la suppression de la ligne « {numDetail} » ?");

        if (!confirme)
        {
            return;
        }

        if (await ExecuterAsync(
                () => _scopeRunner.ExecuterAsync<IPpmService>(
                    service => service.SupprimerDetailAsync(numPpm, numDetail)),
                "La ligne a été supprimée."))
        {
            await ChargerAsync();
        }
    }

    // ---------- Interne ----------

    partial void OnEnteteSelectionneChanged(PpmEntete? value)
    {
        Details.Clear();
        DetailSelectionne = null;

        if (value is not null && !_chargementDetailsSuspendu)
        {
            _ = ChargerDetailsAsync(value.NumPPM);
        }
    }

    private async Task ChargerDetailsAsync(string numPpm)
    {
        await _chargementDetails.WaitAsync();
        try
        {
            var entete = await _scopeRunner.ExecuterAsync<IPpmService, PpmEntete>(
                service => service.ObtenirAsync(numPpm));
            Details.Clear();
            foreach (var detail in entete.Details.OrderBy(d => d.NumPPMDetail))
            {
                Details.Add(detail);
            }
        }
        catch (Exception ex)
        {
            Erreur = ex.Message;
        }
        finally
        {
            _chargementDetails.Release();
        }
    }

    /// <summary>Une ligne correspond-elle à la recherche (tous les champs affichés sont parcourus) ?</summary>
    private static bool Correspond(PpmDetail detail, string recherche)
        => Contient(detail.NumPPMDetail, recherche)
            || Contient(detail.ObjetProjet, recherche)
            || Contient(Libelles.Pour(detail.NatureMarche), recherche)
            || Contient(Libelles.Pour(detail.ModePassation), recherche)
            || Contient(detail.SourceFinancement, recherche)
            || Contient(detail.Comptes, recherche)
            || Contient(detail.ResponsableProcedure, recherche)
            || Contient(detail.ServicesBeneficiairesResume, recherche)
            || Contient(detail.ReferencesDao, recherche)
            || Contient(detail.ReferencesMarche, recherche)
            || Contient(detail.MontantEstimatif.ToString("N0"), recherche)
            || Contient(detail.MontantEstimatif.ToString("0"), recherche)
            || Contient(detail.DateLancementPrevue?.ToString("dd/MM/yyyy"), recherche)
            || Contient(detail.DateOuverturePlisPrevue?.ToString("dd/MM/yyyy"), recherche)
            || Contient(detail.DateAttributionPrevue?.ToString("dd/MM/yyyy"), recherche);

    private static bool Contient(string? valeur, string recherche)
        => valeur is not null && valeur.Contains(recherche, StringComparison.OrdinalIgnoreCase);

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
