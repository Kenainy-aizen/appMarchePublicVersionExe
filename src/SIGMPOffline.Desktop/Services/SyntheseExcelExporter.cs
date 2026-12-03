using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using SIGMPOffline.Domain.Common;

namespace SIGMPOffline.Desktop.Services;

/// <summary>Écrit la synthèse du tableau de bord en classeur XLSX à plusieurs feuilles (sans dépendance externe).</summary>
public static class SyntheseExcelExporter
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PkgRel = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace Types = "http://schemas.openxmlformats.org/package/2006/content-types";

    private const int StyleNormal = 0;
    private const int StyleGras = 1;
    private const int StyleMontant = 2;

    private sealed record Feuille(string Nom, string[] Entetes, IReadOnlyList<object?[]> Lignes, double[] Largeurs);

    /// <summary>Écrit le classeur de synthèse.</summary>
    public static void Ecrire(string chemin, SyntheseTableauDeBord synthese)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chemin);
        ArgumentNullException.ThrowIfNull(synthese);

        var feuilles = Construire(synthese);

        using var fichier = File.Create(chemin);
        using var archive = new ZipArchive(fichier, ZipArchiveMode.Create);

        EcrireXml(archive, "[Content_Types].xml", new XDocument(
            new XElement(Types + "Types",
                new XElement(Types + "Default", new XAttribute("Extension", "rels"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(Types + "Default", new XAttribute("Extension", "xml"),
                    new XAttribute("ContentType", "application/xml")),
                new XElement(Types + "Override", new XAttribute("PartName", "/xl/workbook.xml"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
                new XElement(Types + "Override", new XAttribute("PartName", "/xl/styles.xml"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml")),
                feuilles.Select((_, index) => new XElement(Types + "Override",
                    new XAttribute("PartName", $"/xl/worksheets/sheet{index + 1}.xml"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"))))));

        EcrireXml(archive, "_rels/.rels", new XDocument(
            new XElement(PkgRel + "Relationships",
                new XElement(PkgRel + "Relationship", new XAttribute("Id", "rId1"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"),
                    new XAttribute("Target", "xl/workbook.xml")))));

        EcrireXml(archive, "xl/workbook.xml", new XDocument(
            new XElement(Main + "workbook",
                new XAttribute(XNamespace.Xmlns + "r", Rel),
                new XElement(Main + "sheets",
                    feuilles.Select((feuille, index) => new XElement(Main + "sheet",
                        new XAttribute("name", feuille.Nom),
                        new XAttribute("sheetId", index + 1),
                        new XAttribute(Rel + "id", $"rId{index + 1}")))))));

        EcrireXml(archive, "xl/_rels/workbook.xml.rels", new XDocument(
            new XElement(PkgRel + "Relationships",
                feuilles.Select((_, index) => new XElement(PkgRel + "Relationship",
                    new XAttribute("Id", $"rId{index + 1}"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"),
                    new XAttribute("Target", $"worksheets/sheet{index + 1}.xml"))),
                new XElement(PkgRel + "Relationship",
                    new XAttribute("Id", $"rId{feuilles.Count + 1}"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles"),
                    new XAttribute("Target", "styles.xml")))));

        EcrireXml(archive, "xl/styles.xml", Styles());

        for (var index = 0; index < feuilles.Count; index++)
        {
            EcrireXml(archive, $"xl/worksheets/sheet{index + 1}.xml", EcrireFeuille(feuilles[index]));
        }
    }

    private static List<Feuille> Construire(SyntheseTableauDeBord s)
    {
        var fr = CultureInfo.InvariantCulture;
        var kpi = s.Kpi;

        var resume = new Feuille(
            "Synthèse",
            ["Indicateur", "Valeur"],
            [
                ["Exercice", s.Exercice],
                ["Statut", s.Statut],
                ["Date d'édition", s.DateEdition.ToString("dd/MM/yyyy HH:mm", fr)],
                [null, null],
                ["Marchés", kpi.TotalMarches],
                ["En cours", kpi.MarchesEnCours],
                ["Clôturés", kpi.MarchesClotures],
                ["En réception", kpi.MarchesEnReception],
                ["En retard", kpi.MarchesEnRetard],
                ["Non démarrés", kpi.MarchesNonDemarres],
                ["Taux de clôture (%)", kpi.TauxCloture]
            ],
            [30, 24]);

        string[] entetesBudget = ["Libellé", "Prévisionnel PPM (Ar)", "Engagé (Ar)", "Écart (Ar)", "Taux d'engagement (%)"];
        double[] largeursBudget = [34, 24, 22, 20, 22];

        object?[] LigneBudget(SIGMPOffline.Services.Models.ConsommationBudgetaire c)
            => [c.Libelle, c.Previsionnel, c.Engage, c.Ecart, c.TauxEngagement];

        var trimestres = new Feuille("Trimestres", entetesBudget, s.ParTrimestre.Select(LigneBudget).ToList(), largeursBudget);
        var services = new Feuille("Services", entetesBudget, s.ParService.Select(LigneBudget).ToList(), largeursBudget);
        var natures = new Feuille("Natures", entetesBudget, s.ParNature.Select(LigneBudget).ToList(), largeursBudget);

        var avenants = new Feuille(
            "Avenants",
            [
                "Marché", "Objet", "Montant initial (Ar)", "Variation (Ar)",
                $"Montant (%) — seuil {SeuilsAvenants.SeuilMontantPourcent:0.#}", "Délai initial (j)",
                "Prolongation (j)", $"Délai (%) — seuil {SeuilsAvenants.SeuilDelaiPourcent:0.#}", "Niveau"
            ],
            s.Avenants.Select(a => new object?[]
            {
                a.RefMarche, a.ObjetMarche, a.MontantInitial, a.VariationMontant, a.PourcentageMontant,
                a.DelaiInitialJours, a.ProlongationJours, a.PourcentageDelai, a.LibelleNiveau
            }).ToList(),
            [16, 40, 20, 18, 24, 16, 16, 24, 16]);

        var retards = new Feuille(
            "Retards",
            ["Marché", "Objet", "Date limite", "Jours de retard"],
            s.Retards.Select(r => new object?[]
            {
                r.RefMarche, r.ObjetMarche, r.DateLimite.ToString("dd/MM/yyyy", fr), r.JoursDeRetard
            }).ToList(),
            [16, 40, 16, 16]);

        return [resume, trimestres, services, natures, avenants, retards];
    }

    private static XDocument EcrireFeuille(Feuille feuille)
    {
        var sheetData = new XElement(Main + "sheetData");

        sheetData.Add(new XElement(Main + "row", new XAttribute("r", 1),
            feuille.Entetes.Select((titre, colonne) => Texte(Adresse(colonne, 1), titre, StyleGras))));

        for (var index = 0; index < feuille.Lignes.Count; index++)
        {
            var numero = index + 2;
            var ligne = feuille.Lignes[index];
            sheetData.Add(new XElement(Main + "row", new XAttribute("r", numero),
                ligne.Select((valeur, colonne) => Cellule(Adresse(colonne, numero), valeur))
                     .Where(cellule => cellule is not null)));
        }

        var derniere = Math.Max(feuille.Lignes.Count + 1, 1);
        var colonneFin = Adresse(feuille.Entetes.Length - 1, derniere);

        return new XDocument(new XElement(Main + "worksheet",
            new XElement(Main + "dimension", new XAttribute("ref", $"A1:{colonneFin}")),
            new XElement(Main + "sheetViews", new XElement(Main + "sheetView", new XAttribute("workbookViewId", 0),
                new XElement(Main + "pane", new XAttribute("ySplit", 1), new XAttribute("topLeftCell", "A2"),
                    new XAttribute("activePane", "bottomLeft"), new XAttribute("state", "frozen")))),
            new XElement(Main + "sheetFormatPr", new XAttribute("defaultRowHeight", 18)),
            new XElement(Main + "cols", feuille.Largeurs.Select((largeur, index) => new XElement(Main + "col",
                new XAttribute("min", index + 1), new XAttribute("max", index + 1),
                new XAttribute("width", largeur.ToString(CultureInfo.InvariantCulture)),
                new XAttribute("customWidth", 1)))),
            sheetData,
            new XElement(Main + "pageMargins", new XAttribute("left", 0.4), new XAttribute("right", 0.4),
                new XAttribute("top", 0.6), new XAttribute("bottom", 0.6),
                new XAttribute("header", 0.3), new XAttribute("footer", 0.3)),
            new XElement(Main + "pageSetup", new XAttribute("paperSize", 9),
                new XAttribute("orientation", "landscape"))));
    }

    private static XElement? Cellule(string adresse, object? valeur) => valeur switch
    {
        null => null,
        string texte => Texte(adresse, texte, StyleNormal),
        decimal montant => Nombre(adresse, montant.ToString(CultureInfo.InvariantCulture), StyleMontant),
        int entier => Nombre(adresse, entier.ToString(CultureInfo.InvariantCulture), StyleNormal),
        _ => Texte(adresse, Convert.ToString(valeur, CultureInfo.InvariantCulture), StyleNormal)
    };

    private static XElement Texte(string adresse, string? texte, int style)
        => new(Main + "c", new XAttribute("r", adresse), new XAttribute("t", "inlineStr"), new XAttribute("s", style),
            new XElement(Main + "is", new XElement(Main + "t",
                new XAttribute(XNamespace.Xml + "space", "preserve"), texte ?? string.Empty)));

    private static XElement Nombre(string adresse, string valeur, int style)
        => new(Main + "c", new XAttribute("r", adresse), new XAttribute("s", style), new XElement(Main + "v", valeur));

    private static XDocument Styles()
        => new(new XElement(Main + "styleSheet",
            new XElement(Main + "fonts", new XAttribute("count", 2),
                new XElement(Main + "font", new XElement(Main + "sz", new XAttribute("val", 11)),
                    new XElement(Main + "name", new XAttribute("val", "Calibri"))),
                new XElement(Main + "font", new XElement(Main + "b"), new XElement(Main + "sz", new XAttribute("val", 11)),
                    new XElement(Main + "name", new XAttribute("val", "Calibri")))),
            new XElement(Main + "fills", new XAttribute("count", 2),
                new XElement(Main + "fill", new XElement(Main + "patternFill", new XAttribute("patternType", "none"))),
                new XElement(Main + "fill", new XElement(Main + "patternFill", new XAttribute("patternType", "gray125")))),
            new XElement(Main + "borders", new XAttribute("count", 1),
                new XElement(Main + "border", new XElement(Main + "left"), new XElement(Main + "right"),
                    new XElement(Main + "top"), new XElement(Main + "bottom"), new XElement(Main + "diagonal"))),
            new XElement(Main + "cellStyleXfs", new XAttribute("count", 1),
                new XElement(Main + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 0),
                    new XAttribute("fillId", 0), new XAttribute("borderId", 0))),
            new XElement(Main + "cellXfs", new XAttribute("count", 3),
                new XElement(Main + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 0),
                    new XAttribute("fillId", 0), new XAttribute("borderId", 0), new XAttribute("xfId", 0)),
                new XElement(Main + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 1),
                    new XAttribute("fillId", 0), new XAttribute("borderId", 0), new XAttribute("xfId", 0),
                    new XAttribute("applyFont", 1)),
                new XElement(Main + "xf", new XAttribute("numFmtId", 4), new XAttribute("fontId", 0),
                    new XAttribute("fillId", 0), new XAttribute("borderId", 0), new XAttribute("xfId", 0),
                    new XAttribute("applyNumberFormat", 1))),
            new XElement(Main + "cellStyles", new XAttribute("count", 1),
                new XElement(Main + "cellStyle", new XAttribute("name", "Normal"),
                    new XAttribute("xfId", 0), new XAttribute("builtinId", 0)))));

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
        {
            nom = (char)('A' + ((numero - 1) % 26)) + nom;
        }

        return nom + ligne;
    }
}
