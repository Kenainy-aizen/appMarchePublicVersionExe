using SIGMPOffline.Desktop.ViewModels;
using SIGMPOffline.Desktop.ViewModels.Dialogs;
using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Desktop.Tests;

/// <summary>Tests du contrat des ViewModels de dialogue du module DAO.</summary>
public class DialoguesDaoTests
{
    private static IReadOnlyList<OptionLignePpm> Lignes() =>
    [
        new OptionLignePpm("D-1", "D-1 — Première ligne"),
        new OptionLignePpm("D-2", "D-2 — Deuxième ligne")
    ];

    [Fact]
    public void DossierDao_preselectionne_la_ligne_demandee()
    {
        var vm = new DossierDaoDialogViewModel(Lignes(), null, "D-2");

        Assert.Equal("D-2", vm.LigneSelectionnee?.NumPPMDetail);
    }

    [Fact]
    public void DossierDao_refuse_une_reference_vide()
    {
        var vm = new DossierDaoDialogViewModel(Lignes()) { RefDossier = "  ", ObjetDossier = "Objet" };
        var ferme = false;
        vm.CloseRequested += (_, _) => ferme = true;

        vm.ValiderCommand.Execute(null);

        Assert.False(ferme);
        Assert.NotNull(vm.Erreur);
    }

    [Fact]
    public void DossierDao_refuse_un_objet_vide()
    {
        var vm = new DossierDaoDialogViewModel(Lignes()) { RefDossier = "DOS-1", ObjetDossier = "" };
        var ferme = false;
        vm.CloseRequested += (_, _) => ferme = true;

        vm.ValiderCommand.Execute(null);

        Assert.False(ferme);
        Assert.NotNull(vm.Erreur);
    }

    [Fact]
    public void DossierDao_VersEntite_mappe_la_ligne_selectionnee()
    {
        var vm = new DossierDaoDialogViewModel(Lignes())
        {
            RefDossier = "DOS-9",
            ObjetDossier = "Objet",
            LigneSelectionnee = Lignes()[1],
            CoutCahierCharges = 1000m,
            MontantCaution = 2000m
        };

        var entite = vm.VersEntite();

        Assert.Equal("DOS-9", entite.RefDossier);
        Assert.Equal("D-2", entite.NumPPMDetail);
        Assert.Equal(1000m, entite.CoutCahierCharges);
        Assert.Equal(2000m, entite.MontantCaution);
    }

    [Fact]
    public void DossierDao_VersEntite_conserve_la_date_de_creation_saisie()
    {
        var date = new DateTimeOffset(2025, 6, 15, 0, 0, 0, TimeSpan.Zero);
        var vm = new DossierDaoDialogViewModel(Lignes())
        {
            RefDossier = "DOS-9",
            ObjetDossier = "Objet",
            DateCreation = date
        };

        var entite = vm.VersEntite();

        Assert.Equal(new DateTime(2025, 6, 15), entite.DateCreation);
    }

    [Fact]
    public void DossierDao_la_reference_n_est_modifiable_qu_a_la_creation()
    {
        Assert.True(new DossierDaoDialogViewModel(Lignes()).RefDossierModifiable);

        var existant = new DossierDao { RefDossier = "DOS-1", NumPPMDetail = "D-1" };
        Assert.False(new DossierDaoDialogViewModel(Lignes(), existant).RefDossierModifiable);
    }

    private static IReadOnlyList<Entreprise> Entreprises() =>
    [
        new Entreprise { IdEntreprise = 1, NumStat = "STAT-1", NumNIF = "NIF-1", RaisonSociale = "ACME" },
        new Entreprise { IdEntreprise = 2, NumStat = "STAT-2", NumNIF = "NIF-2", RaisonSociale = "ACME SARL" }
    ];

    [Fact]
    public void Candidat_refuse_une_entreprise_non_selectionnee()
    {
        var vm = new CandidatDialogViewModel(Entreprises());
        var ferme = false;
        vm.CloseRequested += (_, _) => ferme = true;

        vm.ValiderCommand.Execute(null);

        Assert.False(ferme);
        Assert.NotNull(vm.Erreur);
    }

    [Fact]
    public void Candidat_VersEntite_conserve_l_identifiant_et_l_entreprise()
    {
        var entreprises = Entreprises();
        var existant = new Candidat
        {
            IdCandidat = 42,
            IdEntreprise = entreprises[0].IdEntreprise,
            Entreprise = entreprises[0],
            MontantOffre = 10m
        };
        var vm = new CandidatDialogViewModel(entreprises, existant)
        {
            EntrepriseSelectionnee = entreprises[1]
        };

        var entite = vm.VersEntite();

        Assert.Equal(42, entite.IdCandidat);
        Assert.Equal(entreprises[1].IdEntreprise, entite.IdEntreprise);
    }

    [Fact]
    public void Candidat_recherche_filtre_les_entreprises()
    {
        var vm = new CandidatDialogViewModel(Entreprises());

        vm.RechercheEntreprise = "SARL";

        var resultat = Assert.Single(vm.EntreprisesFiltrees);
        Assert.Equal("ACME SARL", resultat.RaisonSociale);
    }

    [Fact]
    public void Acheteur_refuse_une_entreprise_non_selectionnee()
    {
        var vm = new AcheteurDaoDialogViewModel(Entreprises());
        var ferme = false;
        vm.CloseRequested += (_, _) => ferme = true;

        vm.ValiderCommand.Execute(null);

        Assert.False(ferme);
        Assert.NotNull(vm.Erreur);
    }

    [Fact]
    public void Acheteur_VersEntite_mappe_l_entreprise_et_la_date()
    {
        var entreprises = Entreprises();
        var vm = new AcheteurDaoDialogViewModel(entreprises)
        {
            EntrepriseSelectionnee = entreprises[1],
            DateAchat = new DateTimeOffset(2026, 1, 8, 0, 0, 0, TimeSpan.Zero)
        };

        var entite = vm.VersEntite();

        Assert.Equal(entreprises[1].IdEntreprise, entite.IdEntreprise);
        Assert.Equal(new DateTime(2026, 1, 8), entite.DateAchat);
    }

    [Fact]
    public void Acheteur_initialise_la_date_d_achat_par_defaut()
    {
        // Une entité avec DateAchat par défaut ne doit pas lever (dépassement de plage).
        var existant = new AcheteurDao { IdAcheteur = 1, IdEntreprise = 1 };
        var vm = new AcheteurDaoDialogViewModel(Entreprises(), existant);

        Assert.NotNull(vm.DateAchat);
    }
}
