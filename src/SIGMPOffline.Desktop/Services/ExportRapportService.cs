using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using SIGMPOffline.Services.Models;

namespace SIGMPOffline.Desktop.Services;

/// <summary>Écrit et lit les fichiers XLSX générés par l'application et produit des PDF simples.</summary>
public static class ExportRapportService
{
    private static readonly XNamespace MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public static void EcrireExcel(string chemin, TableauRapport rapport)
    {
        using var fichier = File.Create(chemin);
        using var archive = new ZipArchive(fichier, ZipArchiveMode.Create);
        XNamespace contentTypes = "http://schemas.openxmlformats.org/package/2006/content-types";
        XNamespace packageRels = "http://schemas.openxmlformats.org/package/2006/relationships";
        EcrireXml(archive, "[Content_Types].xml", new XDocument(
            new XElement(contentTypes + "Types",
                new XElement(contentTypes + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(contentTypes + "Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
                new XElement(contentTypes + "Override", new XAttribute("PartName", "/xl/workbook.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
                new XElement(contentTypes + "Override", new XAttribute("PartName", "/xl/worksheets/sheet1.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")))));
        EcrireXml(archive, "_rels/.rels", new XDocument(
            new XElement(packageRels + "Relationships",
                new XElement(packageRels + "Relationship", new XAttribute("Id", "rId1"), new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"), new XAttribute("Target", "xl/workbook.xml")))));
        EcrireXml(archive, "xl/workbook.xml", new XDocument(
            new XElement(MainNs + "workbook",
                new XAttribute(XNamespace.Xmlns + "r", RelNs),
                new XElement(MainNs + "sheets", new XElement(MainNs + "sheet",
                    new XAttribute("name", NomFeuille(rapport.Titre)), new XAttribute("sheetId", 1), new XAttribute(RelNs + "id", "rId1"))))));
        EcrireXml(archive, "xl/_rels/workbook.xml.rels", new XDocument(
            new XElement(packageRels + "Relationships",
                new XElement(packageRels + "Relationship", new XAttribute("Id", "rId1"), new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"), new XAttribute("Target", "worksheets/sheet1.xml")))));

        var sheetData = new XElement(MainNs + "sheetData");
        var entete = new XElement(MainNs + "row", new XAttribute("r", 1));
        entete.Add(Cellule("A1", rapport.Titre));
        sheetData.Add(entete);
        var ligneColonnes = new XElement(MainNs + "row", new XAttribute("r", 2));
        for (var c = 0; c < rapport.Colonnes.Count; c++) ligneColonnes.Add(Cellule(Adresse(c, 2), rapport.Colonnes[c]));
        sheetData.Add(ligneColonnes);
        for (var r = 0; r < rapport.Lignes.Count; r++)
        {
            var ligne = new XElement(MainNs + "row", new XAttribute("r", r + 3));
            for (var c = 0; c < rapport.Colonnes.Count; c++)
            {
                var valeur = c < rapport.Lignes[r].Count ? rapport.Lignes[r][c] : string.Empty;
                ligne.Add(CelluleDonnee(Adresse(c, r + 3), rapport.Colonnes[c], valeur));
            }
            sheetData.Add(ligne);
        }
        var derniereAdresse = Adresse(Math.Max(rapport.Colonnes.Count - 1, 0), rapport.Lignes.Count + 2);
        var worksheet = new XDocument(new XElement(MainNs + "worksheet",
            new XElement(MainNs + "dimension", new XAttribute("ref", $"A1:{derniereAdresse}")),
            new XElement(MainNs + "sheetViews", new XElement(MainNs + "sheetView", new XAttribute("workbookViewId", 0))),
            new XElement(MainNs + "sheetFormatPr", new XAttribute("defaultRowHeight", 18)),
            sheetData,
            new XElement(MainNs + "autoFilter", new XAttribute("ref", $"A2:{Adresse(Math.Max(rapport.Colonnes.Count - 1, 0), rapport.Lignes.Count + 2)}"))));
        EcrireXml(archive, "xl/worksheets/sheet1.xml", worksheet);
    }

    public static IReadOnlyList<IReadOnlyList<string>> LireExcel(string chemin)
    {
        using var archive = ZipFile.OpenRead(chemin);
        var chainePartagee = archive.GetEntry("xl/sharedStrings.xml");
        var chaines = chainePartagee is null
            ? []
            : XDocument.Load(chainePartagee.Open()).Descendants(MainNs + "si")
                .Select(si => string.Concat(si.Descendants(MainNs + "t").Select(t => t.Value))).ToArray();
        var feuille = archive.GetEntry("xl/worksheets/sheet1.xml")
            ?? throw new InvalidDataException("Le fichier Excel ne contient pas la première feuille attendue.");
        var lignes = XDocument.Load(feuille.Open()).Descendants(MainNs + "row");
        var resultat = new List<IReadOnlyList<string>>();
        foreach (var ligne in lignes)
        {
            var cellules = new SortedDictionary<int, string>();
            foreach (var cellule in ligne.Elements(MainNs + "c"))
            {
                var reference = (string?)cellule.Attribute("r") ?? string.Empty;
                var colonne = NumeroColonne(reference);
                var type = (string?)cellule.Attribute("t");
                var valeur = type switch
                {
                    "inlineStr" => string.Concat(cellule.Descendants(MainNs + "t").Select(t => t.Value)),
                    "s" when int.TryParse(cellule.Element(MainNs + "v")?.Value, out var index) && index >= 0 && index < chaines.Length => chaines[index],
                    _ => cellule.Element(MainNs + "v")?.Value ?? string.Empty
                };
                cellules[colonne] = valeur;
            }
            if (cellules.Count == 0) { resultat.Add([]); continue; }
            var valeurs = new string[cellules.Keys.Max() + 1];
            foreach (var (index, valeur) in cellules) valeurs[index] = valeur;
            resultat.Add(valeurs);
        }
        return resultat;
    }

    public static void EcrirePdf(string chemin, TableauRapport rapport)
    {
        var lignes = new List<string> { rapport.Titre, $"Généré le {DateTime.Now:dd/MM/yyyy HH:mm}", string.Join(" | ", rapport.Colonnes), new string('-', 110) };
        lignes.AddRange(rapport.Lignes.Select(l => string.Join(" | ", l)));
        // Coupe les lignes trop longues sans perdre de colonnes (les lignes
        // de marchés ont davantage de champs que la largeur d'une page).
        var lignesFormatees = lignes.SelectMany(l => Decouper(NormaliserAscii(l), 165)).ToArray();
        var pages = lignesFormatees.Chunk(48).ToArray();
        if (pages.Length == 0) pages = [["Aucune donnée"]];

        var objets = new List<byte[]>();
        objets.Add(Ascii("<< /Type /Catalog /Pages 2 0 R >>"));
        var idsPages = Enumerable.Range(0, pages.Length).Select(i => 3 + i * 2).ToArray();
        objets.Add(Ascii($"<< /Type /Pages /Kids [{string.Join(" ", idsPages.Select(id => $"{id} 0 R"))}] /Count {pages.Length} >>"));
        foreach (var (page, index) in pages.Select((page, index) => (page, index)))
        {
            var pageId = 3 + index * 2;
            var fluxId = pageId + 1;
            objets.Add(Ascii($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 842 595] /Resources << /Font << /F1 {3 + pages.Length * 2} 0 R >> >> /Contents {fluxId} 0 R >>"));
            var flux = new StringBuilder("BT /F1 8 Tf 32 565 Td 12 TL\n");
            foreach (var ligne in page) flux.Append('(').Append(EchapperPdf(ligne)).Append(") Tj T*\n");
            flux.Append("ET");
            var contenu = Encoding.Latin1.GetBytes(flux.ToString());
            objets.Add(Ascii($"<< /Length {contenu.Length} >>\nstream\n").Concat(contenu).Concat(Ascii("\nendstream")).ToArray());
        }
        objets.Add(Ascii("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"));

        using var fichier = File.Create(chemin);
        Ecrire(fichier, Ascii("%PDF-1.4\n% SIGMP Offline\n"));
        var offsets = new List<long> { 0 };
        for (var i = 0; i < objets.Count; i++)
        {
            offsets.Add(fichier.Position);
            Ecrire(fichier, Ascii($"{i + 1} 0 obj\n")); Ecrire(fichier, objets[i]); Ecrire(fichier, Ascii("\nendobj\n"));
        }
        var xref = fichier.Position;
        Ecrire(fichier, Ascii($"xref\n0 {objets.Count + 1}\n0000000000 65535 f \n"));
        foreach (var offset in offsets.Skip(1)) Ecrire(fichier, Ascii($"{offset:0000000000} 00000 n \n"));
        Ecrire(fichier, Ascii($"trailer\n<< /Size {objets.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF"));
    }

    private static XElement CelluleDonnee(string adresse, string colonne, string? valeur)
    {
        if (EstNumerique(colonne)
            && decimal.TryParse(valeur, NumberStyles.Number, CultureInfo.GetCultureInfo("fr-FR"), out var nombre))
        {
            return new XElement(MainNs + "c", new XAttribute("r", adresse),
                new XElement(MainNs + "v", nombre.ToString(CultureInfo.InvariantCulture)));
        }
        return Cellule(adresse, valeur);
    }

    private static bool EstNumerique(string colonne)
        => colonne == "Exercice"
            || colonne.Contains("Montant", StringComparison.OrdinalIgnoreCase)
            || colonne is "PPM" or "Opérations PPM" or "DAO" or "Marchés"
                or "Marchés clôturés" or "Candidats" or "Acheteurs"
            || colonne.Contains("jours)", StringComparison.OrdinalIgnoreCase)
            || colonne.Contains("caution", StringComparison.OrdinalIgnoreCase)
            || colonne.Contains("cahier des charges", StringComparison.OrdinalIgnoreCase);

    private static XElement Cellule(string adresse, string? valeur)
        => new(MainNs + "c", new XAttribute("r", adresse), new XAttribute("t", "inlineStr"),
            new XElement(MainNs + "is", new XElement(MainNs + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), valeur ?? string.Empty)));

    private static void EcrireXml(ZipArchive archive, string chemin, XDocument document)
    {
        var entree = archive.CreateEntry(chemin, CompressionLevel.Optimal);
        using var flux = entree.Open();
        document.Save(flux);
    }

    private static string Adresse(int colonne, int ligne)
    {
        var nom = string.Empty;
        for (var n = colonne + 1; n > 0; n = (n - 1) / 26) nom = (char)('A' + (n - 1) % 26) + nom;
        return nom + ligne;
    }

    private static int NumeroColonne(string adresse)
    {
        var valeur = 0;
        foreach (var c in adresse.TakeWhile(char.IsLetter)) valeur = valeur * 26 + char.ToUpperInvariant(c) - 'A' + 1;
        return Math.Max(0, valeur - 1);
    }

    private static string NomFeuille(string nom)
    {
        var resultat = new string(nom.Where(c => c is not ('[' or ']' or ':' or '*' or '?' or '/' or '\\')).Take(31).ToArray());
        return string.IsNullOrWhiteSpace(resultat) ? "Rapport" : resultat;
    }

    private static IEnumerable<string> Decouper(string texte, int taille)
    {
        if (texte.Length == 0) { yield return string.Empty; yield break; }
        for (var index = 0; index < texte.Length; index += taille)
            yield return texte.Substring(index, Math.Min(taille, texte.Length - index));
    }

    private static string NormaliserAscii(string texte)
    {
        var normalise = texte.Normalize(NormalizationForm.FormC);
        var resultat = new StringBuilder(normalise.Length);
        foreach (var caractere in normalise)
        {
            if (char.IsControl(caractere))
            {
                resultat.Append(' ');
                continue;
            }
            resultat.Append(caractere switch
            {
                '—' or '–' => '-',
                '’' or '‘' => '\'',
                '“' or '”' => '"',
                '€' => 'E',
                'œ' => 'o',
                'Œ' => 'O',
                _ when caractere <= 255 => caractere,
                _ => '?'
            });
            if (caractere == '€') resultat.Append("UR");
            if (caractere is 'œ' or 'Œ') resultat.Append(caractere == 'œ' ? 'e' : 'E');
        }
        return resultat.ToString();
    }

    private static string EchapperPdf(string texte) => texte.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
    private static byte[] Ascii(string texte) => Encoding.ASCII.GetBytes(texte);
    private static void Ecrire(Stream flux, byte[] octets) => flux.Write(octets, 0, octets.Length);
}
