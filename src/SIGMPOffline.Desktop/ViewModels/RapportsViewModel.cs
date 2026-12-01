using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SIGMPOffline.Desktop.Services;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Domain.Enums;
using SIGMPOffline.Services.Abstractions;
using SIGMPOffline.Services.Models;
using SIGMPOffline.Services.Scoping;

namespace SIGMPOffline.Desktop.ViewModels;

/// <summary>Exports PPM/DAO/marchés, synthèse annuelle et import contrôlé des lignes PPM.</summary>
public partial class RapportsViewModel : PageViewModelBase
{
    private readonly IScopeRunner _scope;
    private readonly IDialogService _dialogues;
    private readonly IFilePickerService _fichiers;
    private IReadOnlyList<TableauRapport> _rapports = [];
    private IReadOnlyList<SyntheseAnnuelle> _syntheses = [];

    public RapportsViewModel(IScopeRunner scope, IDialogService dialogues, IFilePickerService fichiers, ModeLectureService modeLecture)
        : base(modeLecture)
    {
        _scope = scope;
        _dialogues = dialogues;
        _fichiers = fichiers;
    }

    public override string Titre => "Rapports & Import";
    public IReadOnlyList<string> TypesRapport { get; } = ["Plan de passation (PPM)", "Dossiers DAO", "Marchés et exécution", "Synthèse annuelle"];
    public ObservableCollection<PpmEntete> Plans { get; } = [];
    public ObservableCollection<LigneImportPpm> ApercuImport { get; } = [];

    [ObservableProperty] private string _typeRapport = "Plan de passation (PPM)";
    [ObservableProperty] private PpmEntete? _planImport;
    [ObservableProperty] private string? _message;
    [ObservableProperty] private string? _erreur;
    [ObservableProperty] private bool _aUnApercuImport;

    [RelayCommand]
    public override async Task ChargerAsync()
    {
        try
        {
            EstOccupe = true; Erreur = null; Message = null;
            _rapports = await _scope.ExecuterAsync<IRapportService, IReadOnlyList<TableauRapport>>(s => s.ListerRapportsAsync());
            _syntheses = await _scope.ExecuterAsync<IRapportService, IReadOnlyList<SyntheseAnnuelle>>(s => s.ObtenirSyntheseAnnuelleAsync());
            var plans = await _scope.ExecuterAsync<IPpmService, IReadOnlyList<PpmEntete>>(s => s.ListerAvecDetailsAsync());
            Plans.Clear(); foreach (var plan in plans) Plans.Add(plan);
            PlanImport ??= Plans.FirstOrDefault();
        }
        catch (Exception ex) { Erreur = ex.Message; }
        finally { EstOccupe = false; }
    }

    [RelayCommand]
    private async Task ExporterExcel()
        => await ExporterAsync("xlsx");

    [RelayCommand]
    private async Task ExporterPdf()
        => await ExporterAsync("pdf");

    private async Task ExporterAsync(string extension)
    {
        try
        {
            var rapport = ConstruireRapportSelectionne();
            var chemin = await _fichiers.EnregistrerFichierAsync(
                $"Exporter le rapport en {extension.ToUpperInvariant()}",
                $"SIGMP-{NomFichier(rapport.Titre)}-{DateTime.Now:yyyyMMdd}.{extension}", extension);
            if (string.IsNullOrWhiteSpace(chemin)) return;

            EstOccupe = true; Erreur = null; Message = null;
            if (extension == "xlsx") ExportRapportService.EcrireExcel(chemin, rapport);
            else ExportRapportService.EcrirePdf(chemin, rapport);
            Message = $"Rapport exporté : {chemin}";
            await _dialogues.InformerAsync("Export réussi", Message);
        }
        catch (Exception ex) { Erreur = ex.Message; await _dialogues.InformerAsync("Export impossible", ex.Message); }
        finally { EstOccupe = false; }
    }

    [RelayCommand]
    private async Task ChoisirFichierImport()
    {
        if (!PeutModifier) return;
        var chemin = await _fichiers.ChoisirFichierAsync("Choisir le fichier Excel de lignes PPM", "xlsx");
        if (string.IsNullOrWhiteSpace(chemin)) return;
        try
        {
            if (PlanImport is null) throw new InvalidOperationException("Sélectionnez d'abord le PPM de destination.");
            var grille = ExportRapportService.LireExcel(chemin);
            ConstruireApercu(grille);
        }
        catch (Exception ex) { Erreur = ex.Message; ApercuImport.Clear(); AUnApercuImport = false; }
    }

    [RelayCommand]
    private async Task Importer()
    {
        if (!PeutModifier || PlanImport is null || !AUnApercuImport) return;
        var valides = ApercuImport.Where(l => l.EstValide).ToArray();
        if (valides.Length == 0)
        {
            await _dialogues.InformerAsync("Aucune ligne importable", "Corrigez les erreurs indiquées dans le fichier Excel, puis réessayez.");
            return;
        }
        if (!await _dialogues.ConfirmerAsync("Confirmer l'import", $"Ajouter {valides.Length} ligne(s) au PPM « {PlanImport.NumPPM} » ? Les lignes invalides seront ignorées.")) return;

        try
        {
            EstOccupe = true; Erreur = null;
            var importe = 0;
            foreach (var ligne in valides)
            {
                try
                {
                    await _scope.ExecuterAsync<IPpmService>(s => s.AjouterDetailAsync(PlanImport.NumPPM, ligne.VersEntite()));
                    importe++;
                }
                catch (Exception ex) { ligne.Erreur = ex.Message; ligne.EstValide = false; }
            }
            OnPropertyChanged(nameof(ApercuImport));
            Message = $"{importe} ligne(s) importée(s).";
            await _dialogues.InformerAsync("Import terminé", Message + (importe < valides.Length ? $"\n{valides.Length - importe} ligne(s) rejetée(s) ; consultez les erreurs." : string.Empty));
            if (importe > 0) await ChargerAsync();
        }
        catch (Exception ex) { Erreur = ex.Message; await _dialogues.InformerAsync("Import impossible", ex.Message); }
        finally { EstOccupe = false; }
    }

    private TableauRapport ConstruireRapportSelectionne()
    {
        if (TypeRapport == "Synthèse annuelle")
        {
            var lignes = _syntheses.Select(s => (IReadOnlyList<string>)new[]
            {
                s.Exercice.ToString(CultureInfo.InvariantCulture), s.NombrePpm.ToString(CultureInfo.InvariantCulture),
                s.NombreOperationsPpm.ToString(CultureInfo.InvariantCulture), s.MontantPrevu.ToString("0.##", CultureInfo.GetCultureInfo("fr-FR")),
                s.NombreDao.ToString(CultureInfo.InvariantCulture), s.NombreMarches.ToString(CultureInfo.InvariantCulture),
                s.MontantMarches.ToString("0.##", CultureInfo.GetCultureInfo("fr-FR")), s.MarchesClotures.ToString(CultureInfo.InvariantCulture),
                s.TauxCloture.ToString("0.0", CultureInfo.GetCultureInfo("fr-FR")) + " %"
            }).ToArray();
            return new TableauRapport("Synthèse annuelle", ["Exercice", "PPM", "Opérations PPM", "Montant prévu (Ar)", "DAO", "Marchés", "Montant des marchés TTC (Ar)", "Marchés clôturés", "Taux de clôture"], lignes);
        }
        return _rapports.First(r => r.Titre == TypeRapport);
    }

    private void ConstruireApercu(IReadOnlyList<IReadOnlyList<string>> grille)
    {
        ApercuImport.Clear(); Erreur = null;
        var indexEntete = grille.ToList().FindIndex(l => l.Any(c => c.Equals("N° ligne", StringComparison.OrdinalIgnoreCase)));
        if (indexEntete < 0) throw new InvalidDataException("La feuille ne contient pas la colonne « N° ligne ». Utilisez le modèle exporté depuis le rapport PPM.");
        var entetes = grille[indexEntete].Select((nom, index) => (nom: nom.Trim(), index))
            .Where(x => !string.IsNullOrWhiteSpace(x.nom)).ToDictionary(x => x.nom, x => x.index, StringComparer.OrdinalIgnoreCase);
        var existantes = PlanImport!.Details.Select(d => d.NumPPMDetail).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var valeurs in grille.Skip(indexEntete + 1).Where(l => l.Any(c => !string.IsNullOrWhiteSpace(c))))
        {
            string Lire(string nom) => entetes.TryGetValue(nom, out var i) && i < valeurs.Count ? valeurs[i].Trim() : string.Empty;
            var item = new LigneImportPpm
            {
                Numero = Lire("N° ligne"),
                Nature = Lire("Nature"), Objet = Lire("Objet"), Montant = Lire("Montant estimatif (Ar)"),
                Mode = Lire("Mode de passation"), Financement = Lire("Financement"), Comptes = Lire("Comptes"),
                Lancement = Lire("Lancement prévu"), Ouverture = Lire("Ouverture prévue"), Attribution = Lire("Attribution prévue")
            };
            item.Valider(existantes);
            if (!string.IsNullOrWhiteSpace(item.Numero)) existantes.Add(item.Numero);
            ApercuImport.Add(item);
        }
        AUnApercuImport = ApercuImport.Count > 0;
        if (!AUnApercuImport) throw new InvalidDataException("Aucune ligne de données n'a été trouvée sous les en-têtes.");
        Message = $"Aperçu : {ApercuImport.Count} ligne(s), {ApercuImport.Count(l => l.EstValide)} valide(s), {ApercuImport.Count(l => !l.EstValide)} à corriger.";
    }

    partial void OnTypeRapportChanged(string value) => OnPropertyChanged(nameof(TitreRapport));
    partial void OnPlanImportChanged(PpmEntete? value) { ApercuImport.Clear(); AUnApercuImport = false; }
    public string TitreRapport => TypeRapport;

    private static string NomFichier(string valeur)
        => string.Concat(valeur.Where(c => char.IsLetterOrDigit(c) || c == '-')).Replace(' ', '-');
}

public partial class LigneImportPpm : ObservableObject
{
    public string Numero { get; set; } = string.Empty;
    public string Nature { get; set; } = string.Empty;
    public string Objet { get; set; } = string.Empty;
    public string Montant { get; set; } = string.Empty;
    public string Mode { get; set; } = string.Empty;
    public string Financement { get; set; } = string.Empty;
    public string Comptes { get; set; } = string.Empty;
    public string Lancement { get; set; } = string.Empty;
    public string Ouverture { get; set; } = string.Empty;
    public string Attribution { get; set; } = string.Empty;
    [ObservableProperty] private bool _estValide;
    [ObservableProperty] private string? _erreur;

    public void Valider(HashSet<string> numerosExistants)
    {
        var erreurs = new List<string>();
        if (string.IsNullOrWhiteSpace(Numero)) erreurs.Add("N° ligne requis");
        else if (!numerosExistants.Add(Numero)) erreurs.Add("N° ligne déjà présent ou dupliqué");
        if (string.IsNullOrWhiteSpace(Objet)) erreurs.Add("Objet requis");
        var natureValide = Enum.TryParse<NatureMarche>(Nature, true, out var natureParsee)
            && Enum.IsDefined(natureParsee)
            || OptionsEnums.Natures.Any(o => o.Libelle.Equals(Nature, StringComparison.OrdinalIgnoreCase));
        var modeValide = Enum.TryParse<ModePassation>(Mode, true, out var modeParse)
            && Enum.IsDefined(modeParse)
            || OptionsEnums.ModesPassation.Any(o => o.Libelle.Equals(Mode, StringComparison.OrdinalIgnoreCase));
        if (!natureValide) erreurs.Add("Nature inconnue");
        if (!modeValide) erreurs.Add("Mode inconnu");
        if (!TryMontant(Montant, out var montant) || montant < 0) erreurs.Add("Montant invalide");
        if (!LireDate(Lancement, out _) || !LireDate(Ouverture, out _) || !LireDate(Attribution, out _)) erreurs.Add("Date invalide (format AAAA-MM-JJ)");
        else
        {
            LireDate(Lancement, out var d1); LireDate(Ouverture, out var d2); LireDate(Attribution, out var d3);
            if (d1 is not null && d2 is not null && d2 < d1 || d2 is not null && d3 is not null && d3 < d2 || d1 is not null && d3 is not null && d3 < d1) erreurs.Add("Dates hors ordre");
        }
        Erreur = erreurs.Count == 0 ? null : string.Join(" ; ", erreurs);
        EstValide = Erreur is null;
    }

    public PpmDetail VersEntite()
    {
        var nature = OptionsEnums.Natures.FirstOrDefault(o => o.Libelle.Equals(Nature, StringComparison.OrdinalIgnoreCase))?.Valeur
            ?? Enum.Parse<NatureMarche>(Nature, true);
        var mode = OptionsEnums.ModesPassation.FirstOrDefault(o => o.Libelle.Equals(Mode, StringComparison.OrdinalIgnoreCase))?.Valeur
            ?? Enum.Parse<ModePassation>(Mode, true);
        TryMontant(Montant, out var montant);
        return new PpmDetail
        {
            NumPPMDetail = Numero, NatureMarche = nature, ObjetProjet = Objet, MontantEstimatif = montant,
            ModePassation = mode, SourceFinancement = Financement, Comptes = Comptes,
            DateLancementPrevue = LireDate(Lancement, out var a) ? a : null,
            DateOuverturePlisPrevue = LireDate(Ouverture, out var b) ? b : null,
            DateAttributionPrevue = LireDate(Attribution, out var c) ? c : null
        };
    }

    private static bool TryMontant(string texte, out decimal montant)
        => decimal.TryParse(texte, NumberStyles.Number, CultureInfo.GetCultureInfo("fr-FR"), out montant)
            || decimal.TryParse(texte, NumberStyles.Number, CultureInfo.InvariantCulture, out montant);

    private static bool LireDate(string texte, out DateOnly? date)
    {
        date = null;
        if (string.IsNullOrWhiteSpace(texte)) return true;
        if (!DateOnly.TryParse(texte, CultureInfo.InvariantCulture, out var valeur)) return false;
        date = valeur; return true;
    }
}
