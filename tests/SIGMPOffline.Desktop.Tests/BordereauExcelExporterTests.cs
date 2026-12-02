using SIGMPOffline.Desktop.Services;
using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Desktop.Tests;

public class BordereauExcelExporterTests
{
    [Fact]
    public void Classeur_exporte_peut_etre_reimporte_comme_bordereau()
    {
        var chemin = Path.Combine(Path.GetTempPath(), $"bordereau-export-{Guid.NewGuid():N}.xlsx");
        try
        {
            BordereauExcelExporter.Ecrire(chemin,
            [
                new ElementMarche
                {
                    NumeroLigne = 1,
                    Libelle = "Ciment CPJ 42.5",
                    PrixUnitaire = 1500.5m,
                    Quantite = 10m,
                    Unite = "sac"
                }
            ]);

            var ligne = Assert.Single(BordereauExcelImporter.Lire(chemin));
            Assert.Equal("Ciment CPJ 42.5", ligne.Libelle);
            Assert.Equal("1500.5", ligne.PrixUnitaire);
            Assert.Equal("10", ligne.Quantite);
            Assert.Equal("sac", ligne.Unite);
        }
        finally
        {
            if (File.Exists(chemin)) File.Delete(chemin);
        }
    }
}
