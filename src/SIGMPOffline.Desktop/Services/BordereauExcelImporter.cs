using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace SIGMPOffline.Desktop.Services;

/// <summary>Lecteur XLSX minimal du premier onglet pour l'import du bordereau.</summary>
public static class BordereauExcelImporter
{
    private static readonly XNamespace Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace DocumentRelationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelationships = "http://schemas.openxmlformats.org/package/2006/relationships";

    public static IReadOnlyList<LigneBordereauExcel> Lire(string chemin)
    {
        if (!File.Exists(chemin)) throw new FileNotFoundException("Le fichier Excel est introuvable.", chemin);
        using var archive = ZipFile.OpenRead(chemin);
        var sharedStrings = LireChainesPartagees(archive);
        var feuille = LirePremiereFeuille(archive);
        var lignes = XDocument.Load(feuille.Open()).Descendants(Spreadsheet + "row").ToArray();
        var lignesCellules = lignes.Select((row, index) => LireLigne(row, index, sharedStrings)).ToArray();

        var ligneEntetes = Array.FindIndex(lignesCellules, ligne =>
        {
            var noms = ligne.Valeurs.Values.Select(NormaliserEntete).ToHashSet(StringComparer.Ordinal);
            return ContientEntete(noms, "libelle", "designation", "article", "description")
                && ContientEntete(noms, "prixunitaire", "pu", "prix")
                && ContientEntete(noms, "quantite", "qte")
                && ContientEntete(noms, "unite");
        });

        if (ligneEntetes < 0)
        {
            throw new InvalidDataException(
                "En-têtes Excel introuvables. Le fichier doit contenir les colonnes : Libellé, Prix unitaire, Quantité et Unité.");
        }

        var colonnes = lignesCellules[ligneEntetes].Valeurs
            .ToDictionary(cellule => NormaliserEntete(cellule.Value), cellule => cellule.Key, StringComparer.Ordinal);
        var colonneLibelle = TrouverIndex(colonnes, "libelle", "designation", "article", "description");
        var colonnePrix = TrouverIndex(colonnes, "prixunitaire", "pu", "prix");
        var colonneQuantite = TrouverIndex(colonnes, "quantite", "qte");
        var colonneUnite = TrouverIndex(colonnes, "unite");

        var resultat = new List<LigneBordereauExcel>();
        foreach (var ligne in lignesCellules.Skip(ligneEntetes + 1))
        {
            string LireCellule(int colonne) => ligne.Valeurs.GetValueOrDefault(colonne)?.Trim() ?? string.Empty;
            var libelle = LireCellule(colonneLibelle);
            var prix = LireCellule(colonnePrix);
            var quantite = LireCellule(colonneQuantite);
            var unite = LireCellule(colonneUnite);
            if (string.IsNullOrWhiteSpace(libelle) && string.IsNullOrWhiteSpace(prix)
                && string.IsNullOrWhiteSpace(quantite) && string.IsNullOrWhiteSpace(unite))
                continue;

            resultat.Add(new LigneBordereauExcel(ligne.NumeroExcel, libelle, prix, quantite, unite));
            if (resultat.Count > 5000)
                throw new InvalidDataException("Le fichier dépasse la limite de 5 000 lignes par import.");
        }

        if (resultat.Count == 0) throw new InvalidDataException("Aucune ligne d'élément n'a été trouvée après les en-têtes.");
        return resultat;
    }

    private static ZipArchiveEntry LirePremiereFeuille(ZipArchive archive)
    {
        var classeur = archive.GetEntry("xl/workbook.xml")
            ?? throw new InvalidDataException("Le fichier n'est pas un classeur Excel XLSX valide.");
        var id = XDocument.Load(classeur.Open()).Descendants(Spreadsheet + "sheet")
            .Select(sheet => (string?)sheet.Attribute(DocumentRelationships + "id"))
            .FirstOrDefault();
        if (string.IsNullOrWhiteSpace(id)) throw new InvalidDataException("Aucun onglet n'a été trouvé dans le classeur.");

        var relations = archive.GetEntry("xl/_rels/workbook.xml.rels")
            ?? throw new InvalidDataException("Relations des onglets absentes du classeur.");
        var cible = XDocument.Load(relations.Open()).Root?.Elements(PackageRelationships + "Relationship")
            .FirstOrDefault(relation => (string?)relation.Attribute("Id") == id)
            ?.Attribute("Target")?.Value;
        if (string.IsNullOrWhiteSpace(cible)) throw new InvalidDataException("Impossible de localiser le premier onglet du classeur.");

        var chemin = NormaliserCheminXlsx(cible);
        return archive.GetEntry(chemin)
            ?? throw new InvalidDataException("Le premier onglet du classeur est introuvable.");
    }

    private static string[] LireChainesPartagees(ZipArchive archive)
    {
        var entry = archive.GetEntry("xl/sharedStrings.xml");
        if (entry is null) return [];
        return XDocument.Load(entry.Open()).Descendants(Spreadsheet + "si")
            .Select(item => string.Concat(item.Descendants(Spreadsheet + "t").Select(text => text.Value)))
            .ToArray();
    }

    private static LigneCellules LireLigne(XElement row, int index, IReadOnlyList<string> sharedStrings)
    {
        var valeurs = new Dictionary<int, string>();
        foreach (var cell in row.Elements(Spreadsheet + "c"))
        {
            var adresse = (string?)cell.Attribute("r") ?? string.Empty;
            var colonne = NumeroColonne(adresse);
            var valeur = (string?)cell.Attribute("t") switch
            {
                "inlineStr" => string.Concat(cell.Descendants(Spreadsheet + "t").Select(text => text.Value)),
                "s" when int.TryParse(cell.Element(Spreadsheet + "v")?.Value, out var i)
                    && i >= 0 && i < sharedStrings.Count => sharedStrings[i],
                _ => cell.Element(Spreadsheet + "v")?.Value ?? string.Empty
            };
            valeurs[colonne] = valeur;
        }

        var numeroExcel = int.TryParse((string?)row.Attribute("r"), out var numero) ? numero : index + 1;
        return new LigneCellules(numeroExcel, valeurs);
    }

    private static string NormaliserEntete(string texte)
    {
        var normalise = texte.Trim().Normalize(NormalizationForm.FormD);
        return new string(normalise
            .Where(caractere => CharUnicodeInfo.GetUnicodeCategory(caractere) != UnicodeCategory.NonSpacingMark)
            .Where(char.IsLetterOrDigit)
            .Select(char.ToLowerInvariant)
            .ToArray());
    }

    private static bool ContientEntete(HashSet<string> entetes, params string[] aliases)
        => entetes.Any(entete => aliases.Any(alias => entete == alias || entete.StartsWith(alias, StringComparison.Ordinal)));

    private static int TrouverIndex(Dictionary<string, int> entetes, params string[] aliases)
    {
        foreach (var alias in aliases)
        {
            var colonne = entetes.FirstOrDefault(entete =>
                entete.Key == alias || entete.Key.StartsWith(alias, StringComparison.Ordinal));
            if (colonne.Key is not null) return colonne.Value;
        }
        return -1;
    }

    private static int NumeroColonne(string adresse)
    {
        var valeur = 0;
        foreach (var caractere in adresse.TakeWhile(char.IsLetter))
            valeur = valeur * 26 + char.ToUpperInvariant(caractere) - 'A' + 1;
        return Math.Max(0, valeur - 1);
    }

    private static string NormaliserCheminXlsx(string cible)
    {
        var segments = new List<string>();
        var cheminComplet = cible.StartsWith('/') ? cible.TrimStart('/') : $"xl/{cible}";
        foreach (var segment in cheminComplet.Replace('\\', '/').Split('/'))
        {
            if (segment is "" or ".") continue;
            if (segment == "..") { if (segments.Count > 0) segments.RemoveAt(segments.Count - 1); }
            else segments.Add(segment);
        }
        return string.Join('/', segments);
    }

    private sealed record LigneCellules(int NumeroExcel, IReadOnlyDictionary<int, string> Valeurs);
}

/// <summary>Données brutes d'une ligne lue du classeur, avant validation métier.</summary>
public sealed record LigneBordereauExcel(
    int NumeroExcel,
    string Libelle,
    string PrixUnitaire,
    string Quantite,
    string Unite);
