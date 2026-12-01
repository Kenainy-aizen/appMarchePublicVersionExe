using SIGMPOffline.Desktop.ViewModels;
using SIGMPOffline.Domain.Enums;

namespace SIGMPOffline.Desktop.Tests;

public class LigneImportPpmTests
{
    [Fact]
    public void Ligne_valide_est_convertie_en_detail()
    {
        var ligne = new LigneImportPpm
        {
            Numero = "2026-101", Nature = "Travaux", Objet = "Réfection école",
            Montant = "1 250 000", Mode = "Appel d'offres ouvert (DAO)",
            Lancement = "2026-01-10", Ouverture = "2026-02-01", Attribution = "2026-02-10"
        };
        ligne.Valider(new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        Assert.True(ligne.EstValide);
        var detail = ligne.VersEntite();
        Assert.Equal(NatureMarche.Travaux, detail.NatureMarche);
        Assert.Equal(ModePassation.AppelOffresOuvert, detail.ModePassation);
        Assert.Equal(1_250_000m, detail.MontantEstimatif);
        Assert.Equal(new DateOnly(2026, 2, 1), detail.DateOuverturePlisPrevue);
    }

    [Fact]
    public void Ligne_signale_les_doublons_et_dates_hors_ordre()
    {
        var ligne = new LigneImportPpm
        {
            Numero = "D-1", Nature = "Travaux", Objet = "Projet",
            Montant = "12", Mode = "AppelOffresOuvert",
            Lancement = "2026-03-10", Ouverture = "2026-02-01", Attribution = ""
        };
        ligne.Valider(new HashSet<string>(["D-1"], StringComparer.OrdinalIgnoreCase));

        Assert.False(ligne.EstValide);
        Assert.Contains("déjà présent", ligne.Erreur);
        Assert.Contains("hors ordre", ligne.Erreur);
    }
}
