using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Desktop.Services;

/// <summary>Écrit le bordereau courant en classeur XLSX compatible Excel/LibreOffice.</summary>
public static class BordereauExcelExporter
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace DocumentRelationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelationships = "http://schemas.openxmlformats.org/package/2006/relationships";

    public static void Ecrire(string chemin, IReadOnlyList<ElementMarche> elements)
    {
        using var fichier = File.Create(chemin);
        using var archive = new ZipArchive(fichier, ZipArchiveMode.Create);

        EcrireXml(archive, "[Content_Types].xml", new XDocument(
            new XElement(XName.Get("Types", "http://schemas.openxmlformats.org/package/2006/content-types"),
                new XElement(XName.Get("Default", "http://schemas.openxmlformats.org/package/2006/content-types"),
                    new XAttribute("Extension", "rels"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(XName.Get("Default", "http://schemas.openxmlformats.org/package/2006/content-types"),
                    new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
                new XElement(XName.Get("Override", "http://schemas.openxmlformats.org/package/2006/content-types"),
                    new XAttribute("PartName", "/xl/workbook.xml"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
                new XElement(XName.Get("Override", "http://schemas.openxmlformats.org/package/2006/content-types"),
                    new XAttribute("PartName", "/xl/worksheets/sheet1.xml"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")))));

        EcrireXml(archive, "_rels/.rels", new XDocument(
            new XElement(PackageRelationships + "Relationships",
                new XElement(PackageRelationships + "Relationship",
                    new XAttribute("Id", "rId1"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"),
                    new XAttribute("Target", "xl/workbook.xml")))));

        EcrireXml(archive, "xl/workbook.xml", new XDocument(
            new XElement(Main + "workbook",
                new XAttribute(XNamespace.Xmlns + "r", DocumentRelationships),
                new XElement(Main + "sheets",
                    new XElement(Main + "sheet", new XAttribute("name", "Bordereau"),
                        new XAttribute("sheetId", 1), new XAttribute(DocumentRelationships + "id", "rId1"))))));

        EcrireXml(archive, "xl/_rels/workbook.xml.rels", new XDocument(
            new XElement(PackageRelationships + "Relationships",
                new XElement(PackageRelationships + "Relationship",
                    new XAttribute("Id", "rId1"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"),
                    new XAttribute("Target", "worksheets/sheet1.xml")))));

        var sheetData = new XElement(Main + "sheetData");
        var entetes = new[] { "N° ligne", "Libellé", "Prix unitaire (Ar)", "Quantité", "Unité", "Montant HT (Ar)" };
        sheetData.Add(new XElement(Main + "row", new XAttribute("r", 1),
            entetes.Select((entete, index) => CelluleTexte(Adresse(index, 1), entete))));

        for (var index = 0; index < elements.Count; index++)
        {
            var element = elements[index];
            var numero = element.NumeroLigne > 0 ? element.NumeroLigne : index + 1;
            var ligne = index + 2;
            sheetData.Add(new XElement(Main + "row", new XAttribute("r", ligne),
                CelluleNombre(Adresse(0, ligne), numero),
                CelluleTexte(Adresse(1, ligne), element.Libelle),
                CelluleNombre(Adresse(2, ligne), element.PrixUnitaire),
                CelluleNombre(Adresse(3, ligne), element.Quantite),
                CelluleTexte(Adresse(4, ligne), element.Unite),
                CelluleNombre(Adresse(5, ligne), element.MontantLigne)));
        }

        var fin = elements.Count + 1;
        var feuille = new XDocument(new XElement(Main + "worksheet",
            new XElement(Main + "sheetPr", new XElement(Main + "pageSetUpPr", new XAttribute("fitToPage", 1))),
            new XElement(Main + "dimension", new XAttribute("ref", $"A1:F{fin}")),
            new XElement(Main + "sheetViews", new XElement(Main + "sheetView", new XAttribute("workbookViewId", 0),
                new XElement(Main + "pane", new XAttribute("ySplit", 1), new XAttribute("topLeftCell", "A2"),
                    new XAttribute("activePane", "bottomLeft"), new XAttribute("state", "frozen")))),
            new XElement(Main + "cols",
                new XElement(Main + "col", new XAttribute("min", 1), new XAttribute("max", 1), new XAttribute("width", 10), new XAttribute("customWidth", 1)),
                new XElement(Main + "col", new XAttribute("min", 2), new XAttribute("max", 2), new XAttribute("width", 42), new XAttribute("customWidth", 1)),
                new XElement(Main + "col", new XAttribute("min", 3), new XAttribute("max", 3), new XAttribute("width", 20), new XAttribute("customWidth", 1)),
                new XElement(Main + "col", new XAttribute("min", 4), new XAttribute("max", 4), new XAttribute("width", 14), new XAttribute("customWidth", 1)),
                new XElement(Main + "col", new XAttribute("min", 5), new XAttribute("max", 5), new XAttribute("width", 18), new XAttribute("customWidth", 1)),
                new XElement(Main + "col", new XAttribute("min", 6), new XAttribute("max", 6), new XAttribute("width", 20), new XAttribute("customWidth", 1))),
            new XElement(Main + "sheetFormatPr", new XAttribute("defaultRowHeight", 20)),
            sheetData,
            new XElement(Main + "autoFilter", new XAttribute("ref", $"A1:F{fin}")),
            new XElement(Main + "pageMargins", new XAttribute("left", 0.3), new XAttribute("right", 0.3),
                new XAttribute("top", 0.5), new XAttribute("bottom", 0.5), new XAttribute("header", 0.2), new XAttribute("footer", 0.2)),
            new XElement(Main + "pageSetup", new XAttribute("paperSize", 9),
                new XAttribute("orientation", "landscape"), new XAttribute("fitToWidth", 1), new XAttribute("fitToHeight", 0))));
        EcrireXml(archive, "xl/worksheets/sheet1.xml", feuille);
    }

    private static XElement CelluleTexte(string adresse, string? texte)
        => new(Main + "c", new XAttribute("r", adresse), new XAttribute("t", "inlineStr"),
            new XElement(Main + "is", new XElement(Main + "t",
                new XAttribute(XNamespace.Xml + "space", "preserve"), texte ?? string.Empty)));

    private static XElement CelluleNombre(string adresse, decimal valeur)
        => new(Main + "c", new XAttribute("r", adresse),
            new XElement(Main + "v", valeur.ToString(CultureInfo.InvariantCulture)));

    private static XElement CelluleNombre(string adresse, int valeur)
        => new(Main + "c", new XAttribute("r", adresse), new XElement(Main + "v", valeur));

    private static void EcrireXml(ZipArchive archive, string chemin, XDocument document)
    {
        var entree = archive.CreateEntry(chemin, CompressionLevel.Optimal);
        using var flux = entree.Open();
        document.Save(flux);
    }

    private static string Adresse(int colonne, int ligne)
    {
        var nom = string.Empty;
        for (var numero = colonne + 1; numero > 0; numero = (numero - 1) / 26)
            nom = (char)('A' + (numero - 1) % 26) + nom;
        return nom + ligne;
    }
}
