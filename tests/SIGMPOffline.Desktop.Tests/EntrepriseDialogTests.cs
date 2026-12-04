using SIGMPOffline.Desktop.ViewModels.Dialogs;
using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Desktop.Tests;

/// <summary>Tests du formulaire de création / modification d'une entreprise.</summary>
public class EntrepriseDialogTests
{
    private static Entreprise SaisieValide() => new()
    {
        NumStat = " stat-001 ",
        NumNIF = " nif-001 ",
        RaisonSociale = " ACME ",
        Telephone = "034 12 345 67",
        Email = " Contact@ACME.MG "
    };

    [Fact]
    public void Valider_refuse_un_num_stat_vide()
    {
        var vm = new EntrepriseDialogViewModel { NumNif = "NIF", RaisonSociale = "ACME" };
        var ferme = false;
        vm.CloseRequested += (_, _) => ferme = true;

        vm.ValiderCommand.Execute(null);

        Assert.False(ferme);
        Assert.NotNull(vm.Erreur);
    }

    [Fact]
    public void Valider_refuse_un_telephone_non_malgache()
    {
        var vm = new EntrepriseDialogViewModel
        {
            NumStat = "STAT-1",
            NumNif = "NIF-1",
            RaisonSociale = "ACME",
            Telephone = "01 23 45 67 89"
        };
        var ferme = false;
        vm.CloseRequested += (_, _) => ferme = true;

        vm.ValiderCommand.Execute(null);

        Assert.False(ferme);
        Assert.NotNull(vm.Erreur);
    }

    [Fact]
    public void Valider_refuse_un_email_invalide()
    {
        var vm = new EntrepriseDialogViewModel
        {
            NumStat = "STAT-1",
            NumNif = "NIF-1",
            RaisonSociale = "ACME",
            Email = "pas-un-email"
        };
        var ferme = false;
        vm.CloseRequested += (_, _) => ferme = true;

        vm.ValiderCommand.Execute(null);

        Assert.False(ferme);
        Assert.NotNull(vm.Erreur);
    }

    [Fact]
    public void VersEntite_normalise_les_champs()
    {
        var vm = new EntrepriseDialogViewModel(SaisieValide());

        var entite = vm.VersEntite();

        Assert.Equal("STAT-001", entite.NumStat);
        Assert.Equal("NIF-001", entite.NumNIF);
        Assert.Equal("ACME", entite.RaisonSociale);
        Assert.Equal("+261 34 12 345 67", entite.Telephone);
        Assert.Equal("contact@acme.mg", entite.Email);
    }

    [Fact]
    public void Une_entreprise_sans_identifiant_est_une_creation()
    {
        var creation = new EntrepriseDialogViewModel();
        var modification = new EntrepriseDialogViewModel(new Entreprise { IdEntreprise = 7 });

        Assert.Equal("Nouvelle entreprise", creation.Titre);
        Assert.Equal("Modifier l'entreprise", modification.Titre);
        Assert.Equal(7, modification.VersEntite().IdEntreprise);
    }
}
