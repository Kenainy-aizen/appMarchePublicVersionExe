using SIGMPOffline.Desktop.ViewModels;
using SIGMPOffline.Desktop.ViewModels.Dialogs;
using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Desktop.Tests;

/// <summary>
/// Tests de la règle commune des champs numériques : un champ facultatif vidé vaut
/// zéro, un champ obligatoire vidé bloque l'enregistrement avec un message français.
/// </summary>
public class ChampsNumeriquesDialoguesTests
{
    private static IReadOnlyList<OptionLignePpm> Lignes() =>
    [
        new OptionLignePpm("D-1", "D-1 — Première ligne")
    ];

    private static IReadOnlyList<OptionDossier> Dossiers() =>
    [
        new OptionDossier("DOS-1", "DOS-1 — Premier dossier")
    ];

    private static IReadOnlyDictionary<string, IReadOnlyList<OptionTitulaire>> Titulaires() =>
        new Dictionary<string, IReadOnlyList<OptionTitulaire>>
        {
            ["DOS-1"] = [new OptionTitulaire(1, "ACME")]
        };

    private static IReadOnlyList<Entreprise> Entreprises() =>
    [
        new Entreprise
        {
            IdEntreprise = 1,
            NumStat = "STAT-1",
            NumNIF = "NIF-1",
            RaisonSociale = "ACME"
        }
    ];

    private static void VerifierBloqueAvecMessageFrancais(
        DialogViewModelBase vm,
        Func<string?> lireErreur,
        string fragmentAttendu)
    {
        var ferme = false;
        vm.CloseRequested += (_, _) => ferme = true;

        vm.ValiderCommand.Execute(null);

        var erreur = lireErreur();
        Assert.False(ferme);
        Assert.False(string.IsNullOrWhiteSpace(erreur));
        Assert.Contains(fragmentAttendu, erreur);
        Assert.DoesNotContain("Exception", erreur);
    }

    // ---------- PPM : en-tête ----------

    [Fact]
    public void PpmEntete_annee_vide_bloque_et_affiche_un_message_francais()
    {
        var vm = new PpmEnteteDialogViewModel
        {
            NumPPM = "PPM-2026",
            AutoriteContractante = "PRMP",
            AnneeExercice = null
        };

        VerifierBloqueAvecMessageFrancais(vm, () => vm.Erreur, "obligatoire");
        Assert.Equal(0, vm.VersEntite().AnneeExercice);
    }

    [Theory]
    [InlineData(1999)]
    [InlineData(2101)]
    public void PpmEntete_annee_hors_plage_reste_refusee(int annee)
    {
        var vm = new PpmEnteteDialogViewModel
        {
            NumPPM = "PPM-2026",
            AutoriteContractante = "PRMP",
            AnneeExercice = annee
        };

        VerifierBloqueAvecMessageFrancais(vm, () => vm.Erreur, "2000 et 2100");
    }

    // ---------- PPM : ligne de détail et services bénéficiaires ----------

    [Fact]
    public void PpmDetail_montant_estimatif_vide_bloque_et_affiche_un_message_francais()
    {
        var vm = new PpmDetailDialogViewModel
        {
            NumPPMDetail = "D-1",
            ObjetProjet = "Objet",
            MontantEstimatif = null
        };

        VerifierBloqueAvecMessageFrancais(vm, () => vm.Erreur, "obligatoire");
        Assert.Equal(0m, vm.VersEntite().MontantEstimatif);
    }

    [Fact]
    public void PpmDetail_montant_service_vide_bloque_et_affiche_un_message_francais()
    {
        var vm = new PpmDetailDialogViewModel
        {
            NumPPMDetail = "D-1",
            ObjetProjet = "Objet"
        };
        vm.AjouterBeneficiaireCommand.Execute(null);
        vm.Beneficiaires[0].Service = "Service A";
        vm.Beneficiaires[0].Montant = null;

        VerifierBloqueAvecMessageFrancais(vm, () => vm.Erreur, "obligatoire");
    }

    [Fact]
    public void PpmDetail_total_des_services_ignore_les_montants_vides()
    {
        var vm = new PpmDetailDialogViewModel
        {
            NumPPMDetail = "D-1",
            ObjetProjet = "Objet"
        };
        vm.AjouterBeneficiaireCommand.Execute(null);
        vm.AjouterBeneficiaireCommand.Execute(null);
        vm.Beneficiaires[0].Service = "Service A";
        vm.Beneficiaires[1].Service = "Service B";

        vm.Beneficiaires[0].Montant = 1500m;
        vm.Beneficiaires[1].Montant = null;
        Assert.Equal(1500m, vm.MontantEstimatif);

        vm.Beneficiaires[1].Montant = 500m;
        Assert.Equal(2000m, vm.MontantEstimatif);

        vm.Beneficiaires[0].Montant = null;
        Assert.Equal(500m, vm.MontantEstimatif);

        vm.Beneficiaires[1].Montant = null;
        Assert.Equal(0m, vm.MontantEstimatif);
        Assert.Equal(0m, vm.VersEntite().MontantEstimatif);
    }

    // ---------- DAO : candidat et dossier ----------

    [Fact]
    public void Candidat_montant_offre_vide_bloque_et_affiche_un_message_francais()
    {
        var entreprises = Entreprises();
        var vm = new CandidatDialogViewModel(entreprises)
        {
            EntrepriseSelectionnee = entreprises[0],
            MontantOffre = null
        };

        VerifierBloqueAvecMessageFrancais(vm, () => vm.Erreur, "obligatoire");
        Assert.Equal(0m, vm.VersEntite().MontantOffre);
    }

    [Fact]
    public void DossierDao_champs_facultatifs_vides_valent_zero()
    {
        var vm = new DossierDaoDialogViewModel(Lignes())
        {
            RefDossier = "DOS-1",
            ObjetDossier = "Objet",
            CoutCahierCharges = null,
            MontantCaution = null
        };
        var ferme = false;
        vm.CloseRequested += (_, _) => ferme = true;

        vm.ValiderCommand.Execute(null);

        Assert.True(ferme);
        Assert.Null(vm.Erreur);
        var entite = vm.VersEntite();
        Assert.Equal(0m, entite.CoutCahierCharges);
        Assert.Equal(0m, entite.MontantCaution);
    }

    // ---------- Suivi : avenant ----------

    [Fact]
    public void Avenant_champs_facultatifs_vides_valent_zero()
    {
        var vm = new AvenantDialogViewModel
        {
            NumAvenant = "AV-1",
            VariationMontant = null,
            ProlongationJours = null
        };
        var ferme = false;
        vm.CloseRequested += (_, _) => ferme = true;

        vm.ValiderCommand.Execute(null);

        Assert.True(ferme);
        Assert.Null(vm.Erreur);
        var entite = vm.VersEntite();
        Assert.Equal(0m, entite.VariationMontant);
        Assert.Equal(0, entite.ProlongationDelaiJours);
    }

    // ---------- Marché et bordereau ----------

    [Fact]
    public void Marche_montant_ht_vide_bloque_et_affiche_un_message_francais()
    {
        var vm = new MarcheDialogViewModel(Dossiers(), Titulaires())
        {
            RefMarche = "M-1",
            ObjetMarche = "Objet",
            MontantHT = null,
            DelaiExecutionJours = 30
        };

        VerifierBloqueAvecMessageFrancais(vm, () => vm.Erreur, "obligatoire");
    }

    [Fact]
    public void Marche_delai_vide_bloque_et_affiche_un_message_francais()
    {
        var vm = new MarcheDialogViewModel(Dossiers(), Titulaires())
        {
            RefMarche = "M-1",
            ObjetMarche = "Objet",
            MontantHT = 1000m,
            DelaiExecutionJours = null
        };

        VerifierBloqueAvecMessageFrancais(vm, () => vm.Erreur, "obligatoire");
    }

    [Fact]
    public void Marche_champs_vides_ne_levent_pas_d_exception_a_l_enregistrement()
    {
        var vm = new MarcheDialogViewModel(Dossiers(), Titulaires())
        {
            RefMarche = "M-1",
            ObjetMarche = "Objet",
            MontantHT = null,
            DelaiExecutionJours = null
        };

        var entite = vm.VersEntite();

        Assert.Equal(0m, entite.MontantHT);
        Assert.Equal(0, entite.DelaiExecutionJours);
    }

    [Fact]
    public void Element_prix_unitaire_vide_bloque_et_affiche_un_message_francais()
    {
        var vm = new ElementMarcheDialogViewModel
        {
            Libelle = "Ciment",
            PrixUnitaire = null,
            Quantite = 10m
        };

        VerifierBloqueAvecMessageFrancais(vm, () => vm.Erreur, "obligatoire");
    }

    [Fact]
    public void Element_quantite_vide_bloque_et_affiche_un_message_francais()
    {
        var vm = new ElementMarcheDialogViewModel
        {
            Libelle = "Ciment",
            PrixUnitaire = 5000m,
            Quantite = null
        };

        VerifierBloqueAvecMessageFrancais(vm, () => vm.Erreur, "obligatoire");
    }

    [Fact]
    public void Element_champs_vides_ne_levent_pas_d_exception_a_l_enregistrement()
    {
        var vm = new ElementMarcheDialogViewModel
        {
            Libelle = "Ciment",
            PrixUnitaire = null,
            Quantite = null
        };

        var entite = vm.VersEntite();

        Assert.Equal(0m, entite.PrixUnitaire);
        Assert.Equal(0m, entite.Quantite);
    }
}
