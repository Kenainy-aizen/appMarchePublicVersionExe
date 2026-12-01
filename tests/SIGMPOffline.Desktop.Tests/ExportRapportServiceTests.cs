using System.IO.Compression;
using SIGMPOffline.Desktop.Services;
using SIGMPOffline.Services.Models;

namespace SIGMPOffline.Desktop.Tests;

public class ExportRapportServiceTests
{
    [Fact]
    public void Excel_est_un_classeur_ouvrable_et_relisible_par_l_importeur()
    {
        var chemin = Path.Combine(Path.GetTempPath(), $"sigmp-{Guid.NewGuid():N}.xlsx");
        try
        {
            var rapport = new TableauRapport("Plan PPM", ["N° ligne", "Nature", "Objet", "Montant estimatif (Ar)"],
                [new[] { "L-01", "Travaux", "École (lot A)", "1250000,5" }]);
            ExportRapportService.EcrireExcel(chemin, rapport);
            ExportRapportService.EcrireExcel(chemin, rapport);

            using var archive = ZipFile.OpenRead(chemin);
            Assert.Contains(archive.Entries, e => e.FullName == "xl/workbook.xml");
            var lignes = ExportRapportService.LireExcel(chemin);
            Assert.Equal("Plan PPM", lignes[0][0]);
            Assert.Equal("N° ligne", lignes[1][0]);
            Assert.Equal("Nature", lignes[1][1]);
            Assert.Equal("Travaux", lignes[2][1]);
            Assert.Equal("École (lot A)", lignes[2][2]);
            Assert.Equal("1250000.5", lignes[2][3]);
        }
        finally { if (File.Exists(chemin)) File.Delete(chemin); }
    }

    [Fact]
    public void Pdf_est_un_fichier_pdf_avec_catalogue_et_xref()
    {
        var chemin = Path.Combine(Path.GetTempPath(), $"sigmp-{Guid.NewGuid():N}.pdf");
        try
        {
            ExportRapportService.EcrirePdf(chemin, new TableauRapport("Synthèse annuelle", ["Exercice", "Objet"], [["2026", "École"]]));
            var octets = File.ReadAllBytes(chemin);
            var texte = System.Text.Encoding.ASCII.GetString(octets);
            Assert.StartsWith("%PDF-1.4", texte);
            Assert.Contains("/Type /Catalog", texte);
            Assert.Contains("xref", texte);
            Assert.Contains("École", System.Text.Encoding.Latin1.GetString(octets));
            Assert.EndsWith("%%EOF", texte);
        }
        finally { if (File.Exists(chemin)) File.Delete(chemin); }
    }
}
