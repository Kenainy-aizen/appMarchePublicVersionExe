using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SIGMPOffline.Desktop.Services;
using SIGMPOffline.Domain.Common;
using SIGMPOffline.Domain.Enums;
using SIGMPOffline.Services.Abstractions;
using SIGMPOffline.Services.Models;
using SIGMPOffline.Services.Scoping;

namespace SIGMPOffline.Desktop.ViewModels;

/// <summary>Tableau de bord : indicateurs clés et alertes de dépassement de délai.</summary>
public partial class DashboardViewModel : ViewModelBase, IPageViewModel
{
    private const int TailleApercu = 5;
    private static readonly CultureInfo CultureFrancaise = CultureInfo.GetCultureInfo("fr-FR");

    private const string VueTrimestre = "Par trimestre";
    private const string VueService = "Par service bénéficiaire";

    private readonly IScopeRunner _scopeRunner;
    private readonly IFilePickerService? _fichiers;
    private readonly IDialogService? _dialogues;
    private readonly SemaphoreSlim _chargement = new(1, 1);
    private bool _suspendreChargement;
    private DashboardFinancier _financier = DashboardFinancier.Vide;

    /// <param name="scopeRunner">Exécuteur de services dans un scope.</param>
    /// <param name="fichiers">Boîte « Enregistrer sous » pour l'export de la synthèse (fournie par l'injection de dépendances).</param>
    /// <param name="dialogues">Messages utilisateur (fournis par l'injection de dépendances).</param>
    public DashboardViewModel(
        IScopeRunner scopeRunner,
        IFilePickerService? fichiers = null,
        IDialogService? dialogues = null)
    {
        _scopeRunner = scopeRunner ?? throw new ArgumentNullException(nameof(scopeRunner));
        _fichiers = fichiers;
        _dialogues = dialogues;
    }

    /// <summary>Demande l'ouverture d'un marché dans le module Suivi d'exécution.</summary>
    public event EventHandler<string>? MarcheDemandee;

    /// <inheritdoc />
    public string Titre => "Tableau de bord";

    /// <summary>Alertes de retard affichées.</summary>
    public ObservableCollection<AlerteRetard> Alertes { get; } = new();

    /// <summary>Échéances proches affichées.</summary>
    public ObservableCollection<AlerteEcheance> Echeances { get; } = new();

    /// <summary>Marchés avec des informations de suivi manquantes.</summary>
    public ObservableCollection<MarcheIncomplet> MarchesIncomplets { get; } = new();

    /// <summary>Répartition des marchés par statut.</summary>
    public ObservableCollection<RepartitionStatut> Repartition { get; } = new();

    /// <summary>Échéances des trois prochains mois.</summary>
    public ObservableCollection<EcheanceMois> EcheancesMois { get; } = new();

    /// <summary>Consommation budgétaire affichée dans l'histogramme (trimestres ou services selon la vue).</summary>
    public ObservableCollection<ConsommationBudgetaire> Consommation { get; } = new();

    /// <summary>Ventilation financière par nature de marché.</summary>
    public ObservableCollection<ConsommationBudgetaire> ConsommationNatures { get; } = new();

    /// <summary>Marchés proches du plafond d'avenants ou l'ayant dépassé.</summary>
    public ObservableCollection<AlerteAvenant> AlertesAvenants { get; } = new();

    /// <summary>Colonnes verticales prévu / engagé par trimestre.</summary>
    public ObservableCollection<ColonneGraphique> ColonnesTrimestre { get; } = new();

    /// <summary>Colonnes verticales des échéances des trois prochains mois.</summary>
    public ObservableCollection<ColonneGraphique> ColonnesEcheances { get; } = new();

    /// <summary>Parts de l'anneau de répartition par statut (légende comprise).</summary>
    public ObservableCollection<PartDonut> PartsStatut { get; } = new();

    /// <summary>Arcs de l'anneau par nature de marché (natures sans prévisionnel absentes).</summary>
    public ObservableCollection<PartDonut> PartsNatures { get; } = new();

    /// <summary>Légende de l'anneau par nature : les quatre natures, avec prévisionnel et engagé.</summary>
    public ObservableCollection<PartDonut> LegendeNatures { get; } = new();

    [ObservableProperty] private string _vueConsommation = VueTrimestre;
    [ObservableProperty] private int _totalMarches;
    [ObservableProperty] private int _marchesEnCours;
    [ObservableProperty] private int _marchesClotures;
    [ObservableProperty] private int _marchesEnRetard;
    [ObservableProperty] private int _marchesNonDemarres;
    [ObservableProperty] private int _marchesEnReception;
    [ObservableProperty] private decimal _tauxCloture;
    [ObservableProperty] private bool _estOccupe;
    [ObservableProperty] private string? _erreur;
    [ObservableProperty] private string _exerciceFiltre = "Tous";
    [ObservableProperty] private string _statutFiltre = "Tous";
    [ObservableProperty] private string _periodeEcheances = "30 jours";
    [ObservableProperty] private string? _derniereActualisation;
    [ObservableProperty] private bool _afficherToutesAlertes;
    [ObservableProperty] private bool _afficherToutesEcheances;
    [ObservableProperty] private bool _afficherTousIncomplets;

    public ObservableCollection<string> ExercicesDisponibles { get; } = new() { "Tous" };

    public IReadOnlyList<string> StatutsDisponibles { get; } = new[]
        { "Tous", "Non démarré", "En cours", "Réception provisoire", "Réception définitive", "Clôturé", "Résilié", "Annulé" };

    public IReadOnlyList<string> VuesConsommation { get; } = new[] { VueTrimestre, VueService };

    public IReadOnlyList<string> PeriodesDisponibles { get; } = new[] { "7 jours", "30 jours", "60 jours", "90 jours" };

    /// <summary>Taux de clôture formaté.</summary>
    public string TauxClotureAffiche => $"{TauxCloture.ToString("0.#", CultureFrancaise)} %";

    /// <summary>Taux de clôture utilisable par une barre de progression.</summary>
    public double TauxClotureValeur => (double)TauxCloture;

    /// <summary>Nombre de jours de la fenêtre d'échéances.</summary>
    public int NombreJoursEcheances
        => int.TryParse(PeriodeEcheances.Split(' ')[0], out var jours) ? jours : 30;

    public string TitreAlertes => $"Marchés en retard ({Alertes.Count})";

    public string TitreEcheances => $"Échéances à {NombreJoursEcheances} jours ({Echeances.Count})";

    /// <summary>Histogramme vertical affiché pour la vue « Par trimestre ».</summary>
    public bool EstVueTrimestre => VueConsommation == VueTrimestre;

    /// <summary>Barres horizontales affichées pour la vue « Par service bénéficiaire ».</summary>
    public bool EstVueService => VueConsommation == VueService;

    /// <summary>Total prévisionnel affiché au centre de l'anneau des natures.</summary>
    public string TotalNaturesAffiche
        => ConsommationBudgetaire.MontantCompact(_financier.ParNature.Sum(nature => nature.Previsionnel));

    public string TitreAvenants => $"Avenants à surveiller ({AlertesAvenants.Count})";

    /// <summary>Rappel des seuils appliqués aux alertes d'avenants.</summary>
    public string LegendeSeuilsAvenants
        => $"Seuils : montant {SeuilsAvenants.SeuilMontantPourcent:0.#} % · délai {SeuilsAvenants.SeuilDelaiPourcent:0.#} % — orange dès {SeuilsAvenants.RatioPreAlerte * 100m:0} % du seuil, rouge au seuil.";

    /// <summary>Échelle maximale (prévisionnel ou engagé) de l'histogramme de consommation.</summary>
    public double MaximumConsommation => Maximum(Consommation);

    /// <summary>Échelle maximale du graphique par nature de marché.</summary>
    public double MaximumNatures => Maximum(ConsommationNatures);

    public string TitreIncomplets => $"Données de suivi à compléter ({MarchesIncomplets.Count})";

    public IEnumerable<AlerteRetard> AlertesAffichees
        => AfficherToutesAlertes ? Alertes : Alertes.Take(TailleApercu);

    public IEnumerable<AlerteEcheance> EcheancesAffichees
        => AfficherToutesEcheances ? Echeances : Echeances.Take(TailleApercu);

    public IEnumerable<MarcheIncomplet> IncompletsAffiches
        => AfficherTousIncomplets ? MarchesIncomplets : MarchesIncomplets.Take(TailleApercu);

    public bool AlertesLongues => Alertes.Count > TailleApercu;

    public bool EcheancesLongues => Echeances.Count > TailleApercu;

    public bool IncompletsLongs => MarchesIncomplets.Count > TailleApercu;

    public string LibelleAlertes => AfficherToutesAlertes ? "Voir moins" : "Voir tout";

    public string LibelleEcheances => AfficherToutesEcheances ? "Voir moins" : "Voir tout";

    public string LibelleIncomplets => AfficherTousIncomplets ? "Voir moins" : "Voir tout";

    /// <summary>Échelle maximale des barres du graphique mensuel.</summary>
    public int MaximumEcheancesMois => EcheancesMois.Count == 0
        ? 1
        : Math.Max(1, EcheancesMois.Max(mois => mois.Nombre));

    /// <inheritdoc />
    [RelayCommand]
    public async Task ChargerAsync()
    {
        await _chargement.WaitAsync();
        try
        {
            EstOccupe = true;
            Erreur = null;

            var filtre = ConstruireFiltre();
            var instantane = await _scopeRunner.ExecuterAsync<IDashboardService, DashboardInstantane>(
                service => service.ObtenirTableauDeBordAsync(filtre));
            var kpi = instantane.Kpi;
            TotalMarches = kpi.TotalMarches;
            MarchesEnCours = kpi.MarchesEnCours;
            MarchesClotures = kpi.MarchesClotures;
            MarchesEnRetard = kpi.MarchesEnRetard;
            MarchesNonDemarres = kpi.MarchesNonDemarres;
            MarchesEnReception = kpi.MarchesEnReception;
            TauxCloture = kpi.TauxCloture;

            Alertes.Clear();
            foreach (var alerte in instantane.Alertes)
            {
                Alertes.Add(alerte);
            }

            Echeances.Clear();
            foreach (var echeance in instantane.Echeances)
                Echeances.Add(echeance);

            MarchesIncomplets.Clear();
            foreach (var marche in instantane.Incomplets)
                MarchesIncomplets.Add(marche);

            Repartition.Clear();
            foreach (var ligne in instantane.Repartition)
                Repartition.Add(ligne);

            EcheancesMois.Clear();
            foreach (var mois in instantane.EcheancesParMois)
                EcheancesMois.Add(mois);

            ReconstruireGraphiquesOperationnels();

            _financier = instantane.Financier ?? DashboardFinancier.Vide;
            ReconstruireFinancier();

            var exercices = instantane.Exercices;
            var libellesExercices = new List<string> { "Tous" };
            libellesExercices.AddRange(exercices.Select(exercice => exercice.ToString()));
            if (!ExercicesDisponibles.SequenceEqual(libellesExercices))
            {
                _suspendreChargement = true;
                try
                {
                    ExercicesDisponibles.Clear();
                    foreach (var libelle in libellesExercices)
                        ExercicesDisponibles.Add(libelle);

                    if (!ExercicesDisponibles.Contains(ExerciceFiltre))
                        ExerciceFiltre = "Tous";
                }
                finally
                {
                    _suspendreChargement = false;
                }
            }

            DerniereActualisation = $"Mis à jour à {DateTime.Now:HH:mm}";
            NotifierSections();
        }
        catch (Exception ex)
        {
            Erreur = ex.Message;
        }
        finally
        {
            EstOccupe = false;
            _chargement.Release();
        }
    }

    /// <summary>Exporte la synthèse du tableau de bord en PDF, prête à imprimer pour la CRM.</summary>
    [RelayCommand]
    private Task ExporterSynthesePdf()
        => ExporterSyntheseAsync("pdf", SynthesePdfExporter.Ecrire);

    /// <summary>Exporte la synthèse du tableau de bord en classeur Excel.</summary>
    [RelayCommand]
    private Task ExporterSyntheseExcel()
        => ExporterSyntheseAsync("xlsx", SyntheseExcelExporter.Ecrire);

    [RelayCommand]
    private async Task ReinitialiserFiltres()
    {
        _suspendreChargement = true;
        try
        {
            ExerciceFiltre = "Tous";
            StatutFiltre = "Tous";
            PeriodeEcheances = "30 jours";
        }
        finally
        {
            _suspendreChargement = false;
        }

        await ChargerAsync();
    }

    [RelayCommand]
    private void OuvrirMarche(string? refMarche)
    {
        if (!string.IsNullOrWhiteSpace(refMarche))
        {
            MarcheDemandee?.Invoke(this, refMarche);
        }
    }

    [RelayCommand]
    private void BasculerAlertes() => AfficherToutesAlertes = !AfficherToutesAlertes;

    [RelayCommand]
    private void BasculerEcheances() => AfficherToutesEcheances = !AfficherToutesEcheances;

    [RelayCommand]
    private void BasculerIncomplets() => AfficherTousIncomplets = !AfficherTousIncomplets;

    partial void OnVueConsommationChanged(string value)
    {
        OnPropertyChanged(nameof(EstVueTrimestre));
        OnPropertyChanged(nameof(EstVueService));
    }

    partial void OnExerciceFiltreChanged(string value)
    {
        if (!_suspendreChargement)
        {
            _ = ChargerAsync();
        }
    }

    partial void OnStatutFiltreChanged(string value)
    {
        if (!_suspendreChargement)
        {
            _ = ChargerAsync();
        }
    }

    partial void OnPeriodeEcheancesChanged(string value)
    {
        OnPropertyChanged(nameof(NombreJoursEcheances));
        OnPropertyChanged(nameof(TitreEcheances));
        if (!_suspendreChargement)
        {
            _ = ChargerAsync();
        }
    }

    partial void OnAfficherToutesAlertesChanged(bool value)
    {
        OnPropertyChanged(nameof(AlertesAffichees));
        OnPropertyChanged(nameof(LibelleAlertes));
    }

    partial void OnAfficherToutesEcheancesChanged(bool value)
    {
        OnPropertyChanged(nameof(EcheancesAffichees));
        OnPropertyChanged(nameof(LibelleEcheances));
    }

    partial void OnAfficherTousIncompletsChanged(bool value)
    {
        OnPropertyChanged(nameof(IncompletsAffiches));
        OnPropertyChanged(nameof(LibelleIncomplets));
    }

    private DashboardFiltre ConstruireFiltre()
    {
        int? exercice = int.TryParse(ExerciceFiltre, out var annee) ? annee : null;
        var statut = StatutsDisponibles.Contains(StatutFiltre)
            ? OptionsEnums.Statuts.FirstOrDefault(option => option.Libelle == StatutFiltre)?.Valeur
            : null;
        return new DashboardFiltre(exercice, statut, NombreJoursEcheances);
    }

    private async Task ExporterSyntheseAsync(string extension, Action<string, SyntheseTableauDeBord> ecrire)
    {
        if (_fichiers is null)
        {
            return;
        }

        var synthese = ConstruireSynthese();
        var exercice = synthese.Exercice.All(char.IsDigit) ? synthese.Exercice : "tous";
        var chemin = await _fichiers.EnregistrerFichierAsync(
            "Exporter la synthèse du tableau de bord",
            $"Synthese-tableau-de-bord-{exercice}-{synthese.DateEdition:yyyyMMdd}.{extension}",
            extension);
        if (string.IsNullOrWhiteSpace(chemin))
        {
            return;
        }

        try
        {
            EstOccupe = true;
            Erreur = null;
            await Task.Run(() => ecrire(chemin, synthese));

            if (_dialogues is not null)
            {
                await _dialogues.InformerAsync("Export réussi", $"Synthèse exportée : {chemin}");
            }
        }
        catch (Exception ex)
        {
            Erreur = ex.Message;
            if (_dialogues is not null)
            {
                await _dialogues.InformerAsync("Export impossible", ex.Message);
            }
        }
        finally
        {
            EstOccupe = false;
        }
    }

    private SyntheseTableauDeBord ConstruireSynthese()
        => new(
            ExerciceFiltre == "Tous" ? "Tous les exercices" : ExerciceFiltre,
            StatutFiltre == "Tous" ? "Tous les statuts" : StatutFiltre,
            DateTime.Now,
            new DashboardKpi(
                TotalMarches, MarchesEnCours, MarchesClotures,
                MarchesEnRetard, MarchesNonDemarres, MarchesEnReception),
            _financier.ParTrimestre,
            _financier.ParService,
            ConsommationNatures.ToList(),
            _financier.Avenants,
            Alertes.ToList());

    private void ReconstruireFinancier()
    {
        ReconstruireConsommation();
        ReconstruireColonnesTrimestre();
        ReconstruireNatures();

        AlertesAvenants.Clear();
        foreach (var alerte in _financier.Avenants)
        {
            AlertesAvenants.Add(alerte);
        }

        OnPropertyChanged(nameof(TitreAvenants));
    }

    /// <summary>Barres horizontales par service bénéficiaire.</summary>
    private void ReconstruireConsommation()
    {
        Consommation.Clear();
        foreach (var ligne in _financier.ParService)
        {
            Consommation.Add(ligne);
        }

        OnPropertyChanged(nameof(MaximumConsommation));
    }

    private void ReconstruireColonnesTrimestre()
    {
        ColonnesTrimestre.Clear();

        var lignes = _financier.ParTrimestre;
        var maximum = lignes.Count == 0
            ? 0d
            : lignes.Max(ligne => Math.Max(ligne.PrevisionnelValeur, ligne.EngageValeur));

        foreach (var ligne in lignes)
        {
            var taux = ligne.TauxEngagement is { } valeur
                ? $"{valeur.ToString("0.#", CultureFrancaise)} %"
                : "–";

            ColonnesTrimestre.Add(new ColonneGraphique(
                ligne.Libelle,
                taux,
                $"{ligne.Libelle} — {ligne.PrevisionnelAffiche} · {ligne.EngageAffiche}",
                ColonneGraphique.Hauteur(ligne.PrevisionnelValeur, maximum),
                ColonneGraphique.Hauteur(ligne.EngageValeur, maximum),
                true));
        }
    }

    private void ReconstruireNatures()
    {
        ConsommationNatures.Clear();
        LegendeNatures.Clear();

        var entrees = new List<(string Libelle, string Detail, double Valeur, string Couleur)>();
        var total = (double)_financier.ParNature.Sum(nature => nature.Previsionnel);

        for (var index = 0; index < _financier.ParNature.Count; index++)
        {
            var nature = _financier.ParNature[index];
            var ligne = new ConsommationBudgetaire(Libelles.Pour(nature.Nature), nature.Previsionnel, nature.Engage);
            var couleur = PaletteGraphiques.PourNature(index);
            var detail = $"{ligne.PrevisionnelAffiche} · {ligne.EngageAffiche}";

            ConsommationNatures.Add(ligne);
            entrees.Add((ligne.Libelle, detail, ligne.PrevisionnelValeur, couleur));
            LegendeNatures.Add(new PartDonut(
                ligne.Libelle,
                detail,
                couleur,
                string.Empty,
                total > 0 ? ligne.PrevisionnelValeur / total : 0d));
        }

        PartsNatures.Clear();
        foreach (var part in PartDonut.Construire(entrees))
        {
            PartsNatures.Add(part);
        }

        OnPropertyChanged(nameof(MaximumNatures));
        OnPropertyChanged(nameof(TotalNaturesAffiche));
    }

    /// <summary>Anneau de répartition par statut et colonnes des échéances mensuelles.</summary>
    private void ReconstruireGraphiquesOperationnels()
    {
        PartsStatut.Clear();
        var entrees = Repartition.Select(ligne => (
            Libelle: Libelles.Pour(ligne.Statut),
            Detail: $"{ligne.Nombre} marché(s)",
            Valeur: (double)ligne.Nombre,
            Couleur: CouleurStatut(ligne)));
        foreach (var part in PartDonut.Construire(entrees))
        {
            PartsStatut.Add(part);
        }

        ColonnesEcheances.Clear();
        var maximum = EcheancesMois.Count == 0 ? 0d : EcheancesMois.Max(mois => (double)mois.Nombre);
        foreach (var mois in EcheancesMois)
        {
            ColonnesEcheances.Add(new ColonneGraphique(
                mois.Libelle,
                mois.Nombre.ToString(CultureFrancaise),
                $"{mois.Libelle} : {mois.Nombre} échéance(s)",
                ColonneGraphique.Hauteur(mois.Nombre, maximum),
                0d,
                false));
        }
    }

    private static string CouleurStatut(RepartitionStatut ligne)
    {
        if (ligne.EstTermine)
        {
            return PaletteGraphiques.Engage;
        }

        if (ligne.EstEnCours)
        {
            return PaletteGraphiques.Previsionnel;
        }

        return ligne.EstInterrompu ? PaletteGraphiques.Rouge : PaletteGraphiques.Neutre;
    }

    private static double Maximum(IReadOnlyCollection<ConsommationBudgetaire> lignes)
        => lignes.Count == 0
            ? 1d
            : Math.Max(1d, lignes.Max(ligne => Math.Max(ligne.PrevisionnelValeur, ligne.EngageValeur)));

    private void NotifierSections()
    {
        OnPropertyChanged(nameof(TauxClotureAffiche));
        OnPropertyChanged(nameof(TauxClotureValeur));
        OnPropertyChanged(nameof(TitreAlertes));
        OnPropertyChanged(nameof(TitreEcheances));
        OnPropertyChanged(nameof(TitreIncomplets));
        OnPropertyChanged(nameof(AlertesAffichees));
        OnPropertyChanged(nameof(EcheancesAffichees));
        OnPropertyChanged(nameof(IncompletsAffiches));
        OnPropertyChanged(nameof(AlertesLongues));
        OnPropertyChanged(nameof(EcheancesLongues));
        OnPropertyChanged(nameof(IncompletsLongs));
        OnPropertyChanged(nameof(LibelleAlertes));
        OnPropertyChanged(nameof(LibelleEcheances));
        OnPropertyChanged(nameof(LibelleIncomplets));
        OnPropertyChanged(nameof(MaximumEcheancesMois));
    }
}
