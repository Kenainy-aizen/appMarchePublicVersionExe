using System.IO.Compression;
using System.Text;
using SIGMPOffline.Desktop.Services;
using SIGMPOffline.Desktop.ViewModels;

namespace SIGMPOffline.Desktop.Tests;

public class BordereauExcelImporterTests
{
    [Fact]
    public void Lit_les_colonnes_du_premier_onglet_et_ignore_les_lignes_vides()
    {
        var chemin = Path.Combine(Path.GetTempPath(), $"bordereau-{Guid.NewGuid():N}.xlsx");
        try
        {
            CreerClasseur(chemin);

            var lignes = BordereauExcelImporter.Lire(chemin);

            var ligne = Assert.Single(lignes);
            Assert.Equal(2, ligne.NumeroExcel);
            Assert.Equal("Ciment", ligne.Libelle);
            Assert.Equal("1250.5", ligne.PrixUnitaire);
            Assert.Equal("12", ligne.Quantite);
            Assert.Equal("sac", ligne.Unite);

            var apercu = new LigneImportBordereauViewModel(ligne);
            Assert.True(apercu.EstValide);
            var element = apercu.VersEntite();
            Assert.Equal("Ciment", element.Libelle);
            Assert.Equal(1250.5m, element.PrixUnitaire);
            Assert.Equal(12m, element.Quantite);
            Assert.Equal("sac", element.Unite);
            Assert.Equal(string.Empty, element.CodeElement);
        }
        finally
        {
            if (File.Exists(chemin)) File.Delete(chemin);
        }
    }

    [Fact]
    public void Le_modele_fourni_est_importable()
    {
        var racine = new DirectoryInfo(AppContext.BaseDirectory);
        while (racine is not null && !File.Exists(Path.Combine(racine.FullName, "SIGMPOffline.slnx")))
            racine = racine.Parent;
        Assert.NotNull(racine);

        var chemin = Path.Combine(racine!.FullName, "docs", "exemples", "Bordereau-Marche-Exemple.xlsx");
        var lignes = BordereauExcelImporter.Lire(chemin);

        Assert.Equal(3, lignes.Count);
        Assert.Equal("Ciment CPJ 42.5", lignes[0].Libelle);
        Assert.Equal("sac", lignes[0].Unite);
    }

    [Fact]
    public void Refuse_un_classeur_sans_entetes_de_bordereau()
    {
        var chemin = Path.Combine(Path.GetTempPath(), $"bordereau-{Guid.NewGuid():N}.xlsx");
        try
        {
            CreerClasseur(chemin, entetesInvalides: true);
            var erreur = Assert.Throws<InvalidDataException>(() => BordereauExcelImporter.Lire(chemin));
            Assert.Contains("Libellé, Prix unitaire, Quantité et Unité", erreur.Message);
        }
        finally
        {
            if (File.Exists(chemin)) File.Delete(chemin);
        }
    }

    private static void CreerClasseur(string chemin, bool entetesInvalides = false)
    {
        using var archive = new ZipArchive(File.Create(chemin), ZipArchiveMode.Create);
        Ecrire(archive, "xl/workbook.xml", """
            <?xml version="1.0" encoding="UTF-8"?>
            <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"
                      xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
              <sheets><sheet name="Bordereau" sheetId="1" r:id="rId1" /></sheets>
            </workbook>
            """);
        Ecrire(archive, "xl/_rels/workbook.xml.rels", """
            <?xml version="1.0" encoding="UTF-8"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml" />
            </Relationships>
            """);

        var entetes = entetesInvalides
            ? "<row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>Référence</t></is></c></row>"
            : """
              <row r="1">
                <c r="A1" t="inlineStr"><is><t>Libellé</t></is></c>
                <c r="B1" t="inlineStr"><is><t>Prix unitaire</t></is></c>
                <c r="C1" t="inlineStr"><is><t>Quantité</t></is></c>
                <c r="D1" t="inlineStr"><is><t>Unité</t></is></c>
              </row>
              <row r="2">
                <c r="A2" t="inlineStr"><is><t>Ciment</t></is></c>
                <c r="B2"><v>1250.5</v></c>
                <c r="C2"><v>12</v></c>
                <c r="D2" t="inlineStr"><is><t>sac</t></is></c>
              </row>
              <row r="3" />
              """;
        Ecrire(archive, "xl/worksheets/sheet1.xml", $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
              <sheetData>{entetes}</sheetData>
            </worksheet>
            """);
    }

    private static void Ecrire(ZipArchive archive, string chemin, string contenu)
    {
        using var writer = new StreamWriter(archive.CreateEntry(chemin).Open(), new UTF8Encoding(false));
        writer.Write(contenu);
    }
}
