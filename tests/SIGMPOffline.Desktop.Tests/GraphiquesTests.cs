using SIGMPOffline.Desktop.ViewModels;
using SIGMPOffline.Services.Models;

namespace SIGMPOffline.Desktop.Tests;

/// <summary>Tests des briques des graphiques du tableau de bord (anneaux, colonnes, montants compacts).</summary>
public class GraphiquesTests
{
    [Fact]
    public void Un_anneau_ignore_les_valeurs_nulles_et_repartit_les_fractions()
    {
        var parts = PartDonut.Construire(
        [
            ("A", "a", 3d, "#111111"),
            ("B", "b", 0d, "#222222"),
            ("C", "c", 1d, "#333333")
        ]);

        Assert.Equal(2, parts.Count);
        Assert.Equal(0.75d, parts[0].Fraction, 6);
        Assert.Equal(0.25d, parts[1].Fraction, 6);
        Assert.Equal("75 %", parts[0].PourcentageAffiche);
        Assert.All(parts, part => Assert.StartsWith("M ", part.DonneesArc));
    }

    [Fact]
    public void Un_anneau_a_une_seule_part_dessine_un_cercle_complet()
    {
        var part = Assert.Single(PartDonut.Construire([("Seul", "", 5d, "#4A7FB5")]));

        Assert.Equal(1d, part.Fraction, 6);
        Assert.Equal(2, part.DonneesArc.Split('A').Length - 1);
    }

    [Fact]
    public void Un_anneau_sans_valeur_positive_est_vide()
    {
        Assert.Empty(PartDonut.Construire([("A", "", 0d, "#000000")]));
        Assert.Empty(PartDonut.Construire([]));
    }

    [Fact]
    public void Les_donnees_d_arc_utilisent_le_point_decimal_quelle_que_soit_la_culture()
    {
        var culture = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");

            var parts = PartDonut.Construire([("A", "", 1d, "#111111"), ("B", "", 2d, "#222222")]);

            // « M x,y A 46,46 0 grand 1 x,y » : décimales avec un point, jamais une virgule.
            const string motif = @"^M \d+(\.\d+)?,\d+(\.\d+)? A 46,46 0 [01] 1 \d+(\.\d+)?,\d+(\.\d+)?$";
            Assert.All(parts, part => Assert.Matches(motif, part.DonneesArc));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = culture;
        }
    }

    [Fact]
    public void La_pastille_de_legende_a_la_couleur_de_la_part()
    {
        var part = Assert.Single(PartDonut.Construire([("A", "", 1d, "#4A7FB5")]));

        var pinceau = Assert.IsAssignableFrom<Avalonia.Media.ISolidColorBrush>(part.Pinceau);
        Assert.Equal(0x4A, pinceau.Color.R);
        Assert.Equal(0xB5, pinceau.Color.B);
    }

    [Theory]
    [InlineData(0, 100, 0)]
    [InlineData(100, 100, 120)]
    [InlineData(50, 100, 60)]
    [InlineData(0.1, 100, 2)]
    [InlineData(10, 0, 0)]
    public void Les_hauteurs_de_colonne_restent_dans_la_zone_et_visibles(double valeur, double maximum, double attendu)
        => Assert.Equal(attendu, ColonneGraphique.Hauteur(valeur, maximum), 6);

    [Theory]
    [InlineData(950, "950 Ar")]
    [InlineData(12_500, "12,5 k Ar")]
    [InlineData(1_200_000, "1,2 M Ar")]
    [InlineData(3_400_000_000, "3,4 Md Ar")]
    public void Les_montants_compacts_utilisent_l_unite_adaptee(long montant, string attendu)
        => Assert.Equal(attendu, ConsommationBudgetaire.MontantCompact(montant));

    [Fact]
    public void Les_jauges_d_avenant_sont_plafonnees_a_l_echelle()
    {
        var alerte = new AlerteAvenant("M-1", "Objet", 100m, 100m, 100m, 100, 0, 0m,
            NiveauAvenant.Depassement, NiveauAvenant.Normal);

        Assert.Equal(AlerteAvenant.EchelleJauge, alerte.JaugeMontant);
        Assert.Equal(0d, alerte.JaugeDelai);
        Assert.True(alerte.MontantEstDepassement);
        Assert.False(alerte.DelaiEstAttention);
    }
}
