using System.IO.Compression;
using System.Text;
using SIGMPOffline.Desktop.Services;
using SIGMPOffline.Services.Models;

namespace SIGMPOffline.Desktop.Tests;

/// <summary>Tests des exports de la synthèse du tableau de bord (PDF et Excel).</summary>
public class SyntheseExportersTests
{
    private static SyntheseTableauDeBord Synthese(int retards = 2) => new(
        "2026",
        "Tous les statuts",
        new DateTime(2026, 12, 3, 9, 30, 0),
        new DashboardKpi(10, 4, 3, retards, 3, 2),
        [new ConsommationBudgetaire("T1", 1_000_000m, 800_000m), new ConsommationBudgetaire("T2", 500_000m, 0m)],
        [new ConsommationBudgetaire("00-71-0-010-00000", 1_000_000m, 800_000m)],
        [new ConsommationBudgetaire("Travaux", 1_000_000m, 800_000m), new ConsommationBudgetaire("Services", 0m, 0m)],
        [
            new AlerteAvenant("M-001", "Réhabilitation route", 900_000m, 270_000m, 30m, 100, 0, 0m,
                NiveauAvenant.Depassement, NiveauAvenant.Normal),
            new AlerteAvenant("M-002", "Achat fournitures", 500_000m, 125_000m, 25m, 60, 0, 0m,
                NiveauAvenant.Attention, NiveauAvenant.Normal)
        ],
        Enumerable.Range(1, retards)
            .Select(i => new AlerteRetard($"R-{i:000}", $"Objet {i}", new DateOnly(2026, 11, 1), i))
            .ToList());

    private static string Chemin(string extension) => Path.Combine(Path.GetTempPath(), $"synthese-{Guid.NewGuid():N}.{extension}");

    [Fact]
    public void Le_pdf_de_synthese_est_un_pdf_valide()
    {
        var chemin = Chemin("pdf");
        try
        {
            SynthesePdfExporter.Ecrire(chemin, Synthese());

            var octets = File.ReadAllBytes(chemin);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(octets, 0, 5));
            Assert.True(octets.Length > 1000);
        }
        finally
        {
            if (File.Exists(chemin)) File.Delete(chemin);
        }
    }

    [Fact]
    public void Le_pdf_de_synthese_gere_les_listes_vides_et_longues()
    {
        var vide = Chemin("pdf");
        var longue = Chemin("pdf");
        try
        {
            SynthesePdfExporter.Ecrire(vide, Synthese(retards: 0) with
            {
                ParTrimestre = [], ParService = [], ParNature = [], Avenants = []
            });
            SynthesePdfExporter.Ecrire(longue, Synthese(retards: 120));

            Assert.True(File.Exists(vide));
            Assert.True(new FileInfo(longue).Length > new FileInfo(vide).Length);
        }
        finally
        {
            if (File.Exists(vide)) File.Delete(vide);
            if (File.Exists(longue)) File.Delete(longue);
        }
    }

    [Fact]
    public void Le_classeur_excel_contient_une_feuille_par_rubrique()
    {
        var chemin = Chemin("xlsx");
        try
        {
            SyntheseExcelExporter.Ecrire(chemin, Synthese());

            using var archive = ZipFile.OpenRead(chemin);
            var noms = archive.Entries.Select(entree => entree.FullName).ToList();
            for (var feuille = 1; feuille <= 6; feuille++)
            {
                Assert.Contains($"xl/worksheets/sheet{feuille}.xml", noms);
            }

            Assert.Contains("xl/styles.xml", noms);

            using var lecteur = new StreamReader(archive.GetEntry("xl/workbook.xml")!.Open());
            var classeur = lecteur.ReadToEnd();
            foreach (var nom in new[] { "Synthèse", "Trimestres", "Services", "Natures", "Avenants", "Retards" })
            {
                Assert.Contains(nom, classeur);
            }
        }
        finally
        {
            if (File.Exists(chemin)) File.Delete(chemin);
        }
    }
}
