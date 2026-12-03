using System.Globalization;
using SIGMPOffline.Desktop.ViewModels;
using SIGMPOffline.Domain.Entities;
using SkiaSharp;

namespace SIGMPOffline.Desktop.Services;

/// <summary>
/// Écrit le détail d'un Plan de Passation des Marchés au format PDF (A4 paysage),
/// sur le modèle du document officiel : bloc d'en-tête, tableau des lignes, zone de signature.
/// Le PDF est produit avec SkiaSharp (déjà embarqué par Avalonia) : aucune dépendance supplémentaire.
/// </summary>
public static class PpmPdfExporter
{
    // ---------- Géométrie de la page (en points PDF, A4 paysage) ----------

    private const float LargeurPage = 841.89f;
    private const float HauteurPage = 595.28f;
    private const float Marge = 28f;
    private const float LargeurUtile = LargeurPage - (2 * Marge);

    private const float RemplissageCellule = 2.5f;
    private const float HauteurBlocTitre = 62f;
    private const float HauteurGroupe = 12f;
    private const float HauteurSousEntete = 40f;
    private const float HauteurEntete = HauteurGroupe + HauteurSousEntete;
    private const float HauteurSignature = 60f;
    private const float HauteurPied = 16f;

    // ---------- Colonnes du tableau ----------

    private const int ColNature = 0;
    private const int ColObjet = 1;
    private const int ColMontantInitial = 2;
    private const int ColNouveauMontant = 3;
    private const int ColMode = 4;
    private const int ColFinancement = 5;
    private const int ColService = 6;
    private const int ColCompte = 7;
    private const int ColMontantBeneficiaire = 8;
    private const int ColNouveauBeneficiaire = 9;
    private const int ColLancement = 10;
    private const int ColOuverture = 11;
    private const int ColAttribution = 12;

    private static readonly float[] Largeurs =
        [58, 108, 62, 52, 66, 42, 90, 40, 64, 60, 48, 48, 48];

    private static readonly string[] Titres =
    [
        "NATURE",
        "OBJET",
        "MONTANT\nESTIMATIF\nINITIAL",
        "NOUVEAU\nMONTANT\nESTIMATIF",
        "MODE DE PASSATION",
        "FINAN-\nCEMENT",
        "SERVICE\nBENEFICIAIRE",
        "COMPTE",
        "MONTANT\nESTIMATIF PAR\nBENEFICIAIRE",
        "NOUVEAU\nMONTANT\nESTIMATIF PAR\nBENEFICIAIRE",
        "DATE DE\nLANCEMENT",
        "DATE\nOUVERTURE\nDES PLIS",
        "DATE\nD'ATTRI-\nBUTION"
    ];

    private static readonly Alignement[] Alignements =
    [
        Alignement.Centre, Alignement.Gauche, Alignement.Droite, Alignement.Droite,
        Alignement.Centre, Alignement.Centre, Alignement.Gauche, Alignement.Centre,
        Alignement.Droite, Alignement.Droite, Alignement.Centre, Alignement.Centre,
        Alignement.Centre
    ];

    /// <summary>Colonnes dont la cellule couvre toute la hauteur de la ligne.</summary>
    private static readonly int[] ColonnesFusionnees =
    [
        ColNature, ColObjet, ColMontantInitial, ColNouveauMontant, ColMode, ColFinancement,
        ColCompte, ColLancement, ColOuverture, ColAttribution
    ];

    private static readonly SKTypeface Normale = ChargerPolice(SKFontStyle.Normal);
    private static readonly SKTypeface Grasse = ChargerPolice(SKFontStyle.Bold);

    private static readonly float[] Abscisses = CalculerAbscisses();

    private enum Alignement
    {
        Gauche,
        Centre,
        Droite
    }

    /// <summary>
    /// Écrit le PDF du plan.
    /// </summary>
    /// <param name="chemin">Fichier de destination (écrasé s'il existe).</param>
    /// <param name="entete">En-tête du plan (autorité, dates, numéro de mise à jour).</param>
    /// <param name="lignes">Lignes de détail du plan, avec leurs bénéficiaires.</param>
    /// <param name="nomPrmp">Nom de la PRMP (facultatif).</param>
    public static void Ecrire(string chemin, PpmEntete entete, IReadOnlyList<PpmDetail> lignes, string? nomPrmp)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chemin);
        ArgumentNullException.ThrowIfNull(entete);
        ArgumentNullException.ThrowIfNull(lignes);

        using var polices = new Polices();
        var miseEnPage = lignes
            .OrderBy(ligne => ligne.NumPPMDetail, StringComparer.OrdinalIgnoreCase)
            .Select(ligne => Preparer(ligne, polices))
            .ToList();

        var pages = Paginer(miseEnPage);

        using var flux = File.Create(chemin);
        using var document = SKDocument.CreatePdf(flux, new SKDocumentPdfMetadata
        {
            Title = $"Plan de passation des marchés n° {entete.NumPPM}",
            Creator = "SIGMP Offline"
        });

        using var trait = new SKPaint { Color = SKColors.Black, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 0.5f };
        using var encre = new SKPaint { Color = SKColors.Black, IsAntialias = true, Style = SKPaintStyle.Fill };
        using var encreGrise = new SKPaint { Color = new SKColor(0x66, 0x66, 0x66), IsAntialias = true, Style = SKPaintStyle.Fill };

        for (var numero = 0; numero < pages.Count; numero++)
        {
            var canvas = document.BeginPage(LargeurPage, HauteurPage);

            DessinerBlocTitre(canvas, entete, nomPrmp, polices, encre, trait);
            DessinerEntete(canvas, polices, encre, trait);

            var y = Marge + HauteurBlocTitre + HauteurEntete;
            foreach (var ligne in pages[numero].Lignes)
            {
                DessinerLigne(canvas, ligne, y, polices, encre, trait);
                y += ligne.Hauteur;
            }

            if (pages[numero].AvecSignature)
            {
                DessinerSignature(canvas, y + 16f, polices, encre);
            }

            var pied = $"Page {numero + 1} / {pages.Count}";
            canvas.DrawText(
                pied,
                LargeurPage - Marge - polices.Pied.MeasureText(pied),
                HauteurPage - Marge + 6f,
                polices.Pied,
                encreGrise);

            document.EndPage();
        }

        document.Close();
    }

    // ---------- Préparation des lignes ----------

    private static LigneMiseEnPage Preparer(PpmDetail detail, Polices polices)
    {
        var hauteurLigne = polices.Corps.Size * 1.25f;
        var textes = new Dictionary<int, IReadOnlyList<string>>
        {
            [ColNature] = Couper(Libelles.Pour(detail.NatureMarche).ToUpperInvariant(), polices.Corps, LargeurTexte(ColNature)),
            [ColObjet] = Couper(detail.ObjetProjet, polices.Corps, LargeurTexte(ColObjet)),
            [ColMontantInitial] = Couper(Montant(detail.MontantEstimatif), polices.Corps, LargeurTexte(ColMontantInitial)),
            [ColNouveauMontant] = Couper(Montant(0m), polices.Corps, LargeurTexte(ColNouveauMontant)),
            [ColMode] = Couper(Libelles.Pour(detail.ModePassation).ToUpperInvariant(), polices.Corps, LargeurTexte(ColMode)),
            [ColFinancement] = Couper(detail.SourceFinancement, polices.Corps, LargeurTexte(ColFinancement)),
            [ColCompte] = Couper(ComptesAffiches(detail.Comptes), polices.Corps, LargeurTexte(ColCompte)),
            [ColLancement] = Couper(Date(detail.DateLancementPrevue), polices.Corps, LargeurTexte(ColLancement)),
            [ColOuverture] = Couper(Date(detail.DateOuverturePlisPrevue), polices.Corps, LargeurTexte(ColOuverture)),
            [ColAttribution] = Couper(Date(detail.DateAttributionPrevue), polices.Corps, LargeurTexte(ColAttribution))
        };

        var sousLignes = detail.Beneficiaires.Count == 0
            ? new List<SousLigne> { CreerSousLigne(string.Empty, string.Empty, string.Empty, polices, hauteurLigne) }
            : detail.Beneficiaires
                .Select(b => CreerSousLigne(b.Service, Montant(b.Montant), Montant(0m), polices, hauteurLigne))
                .ToList();

        var hauteurFusionnee = textes.Values.Max(lignes => HauteurTexte(lignes.Count, hauteurLigne));
        var hauteurSousLignes = sousLignes.Sum(sousLigne => sousLigne.Hauteur);
        var hauteur = Math.Max(hauteurFusionnee, hauteurSousLignes);

        // Si le texte des cellules fusionnées dépasse les bénéficiaires, la dernière sous-ligne absorbe l'écart.
        sousLignes[^1].Hauteur += hauteur - hauteurSousLignes;

        return new LigneMiseEnPage(textes, sousLignes, hauteur);
    }

    private static SousLigne CreerSousLigne(string service, string montant, string nouveau, Polices polices, float hauteurLigne)
    {
        var lignesService = Couper(service, polices.Corps, LargeurTexte(ColService));
        return new SousLigne(lignesService, montant, nouveau, HauteurTexte(lignesService.Count, hauteurLigne));
    }

    private static float HauteurTexte(int nombreLignes, float hauteurLigne)
        => (Math.Max(nombreLignes, 1) * hauteurLigne) + (2 * RemplissageCellule);

    /// <summary>Répartit les lignes sur les pages ; ajoute une page si la signature ne tient pas sous la dernière ligne.</summary>
    private static List<PageMiseEnPage> Paginer(IReadOnlyList<LigneMiseEnPage> lignes)
    {
        var debut = Marge + HauteurBlocTitre + HauteurEntete;
        var limite = HauteurPage - Marge - HauteurPied;

        var pages = new List<PageMiseEnPage>();
        var courante = new PageMiseEnPage();
        var y = debut;

        foreach (var ligne in lignes)
        {
            if (y + ligne.Hauteur > limite && courante.Lignes.Count > 0)
            {
                pages.Add(courante);
                courante = new PageMiseEnPage();
                y = debut;
            }

            courante.Lignes.Add(ligne);
            y += ligne.Hauteur;
        }

        pages.Add(courante);

        if (y + 16f + HauteurSignature > limite)
        {
            pages.Add(new PageMiseEnPage { AvecSignature = true });
        }
        else
        {
            courante.AvecSignature = true;
        }

        return pages;
    }

    // ---------- Dessin ----------

    private static void DessinerBlocTitre(
        SKCanvas canvas, PpmEntete entete, string? nomPrmp, Polices polices, SKPaint encre, SKPaint trait)
    {
        // Titre du document, centré en haut de page ; l'année est celle de l'exercice du plan.
        var titre = $"PLAN DE PASSATION DES MARCHES POUR L'ANNEE {entete.AnneeExercice}";
        var largeurTitre = polices.TitreDocument.MeasureText(titre);
        var xTitre = (LargeurPage - largeurTitre) / 2f;
        var baseTitre = Marge + 10f;
        canvas.DrawText(titre, xTitre, baseTitre, polices.TitreDocument, encre);
        canvas.DrawLine(xTitre, baseTitre + 2f, xTitre + largeurTitre, baseTitre + 2f, trait);

        var baseHaute = Marge + 36f;
        var baseBasse = baseHaute + 12f;

        // Gauche : autorité contractante et nom de la PRMP.
        DessinerEtiquetteEtValeur(canvas, Marge, baseHaute, "Autorité Contractante:", entete.AutoriteContractante, true, polices, encre, trait);
        DessinerEtiquetteEtValeur(canvas, Marge, baseBasse, "Nom de la PRMP:", nomPrmp ?? string.Empty, true, polices, encre, trait);

        // Droite : bloc aligné sur la marge droite, texte justifié à gauche à l'intérieur.
        var elaboration = entete.DateElaboration.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        var miseAJour = MiseAJourAffichee(entete);

        const string etiquetteHaute = "Date d'établissement du Document initial:";
        const string etiquetteBasse = "Numéro et date de la dernière mise à jour:";

        var largeurHaute = polices.Titre.MeasureText(etiquetteHaute) + polices.Titre.MeasureText(" " + elaboration);
        var largeurBasse = polices.Titre.MeasureText(etiquetteBasse) + polices.Titre.MeasureText(" " + miseAJour);
        var x = LargeurPage - Marge - Math.Max(largeurHaute, largeurBasse);

        DessinerEtiquetteEtValeur(canvas, x, baseHaute, etiquetteHaute, elaboration, false, polices, encre, trait);
        DessinerEtiquetteEtValeur(canvas, x, baseBasse, etiquetteBasse, miseAJour, false, polices, encre, trait);
    }

    private static void DessinerEtiquetteEtValeur(
        SKCanvas canvas, float x, float baseline, string etiquette, string valeur, bool valeurEnGras,
        Polices polices, SKPaint encre, SKPaint trait)
    {
        canvas.DrawText(etiquette, x, baseline, polices.Titre, encre);

        var largeurEtiquette = polices.Titre.MeasureText(etiquette);
        canvas.DrawLine(x, baseline + 1.5f, x + largeurEtiquette, baseline + 1.5f, trait);

        if (valeur.Length > 0)
        {
            var police = valeurEnGras ? polices.TitreGras : polices.Titre;
            canvas.DrawText(valeur, x + largeurEtiquette + 3f, baseline, police, encre);
        }
    }

    private static void DessinerEntete(SKCanvas canvas, Polices polices, SKPaint encre, SKPaint trait)
    {
        var haut = Marge + HauteurBlocTitre;

        // Colonnes simples : une cellule sur toute la hauteur de l'en-tête.
        for (var colonne = 0; colonne < Largeurs.Length; colonne++)
        {
            if (colonne is >= ColService and <= ColNouveauBeneficiaire and not ColCompte)
            {
                continue;
            }

            var zone = new SKRect(Abscisses[colonne], haut, Abscisses[colonne] + Largeurs[colonne], haut + HauteurEntete);
            canvas.DrawRect(zone, trait);
            DessinerTexte(canvas, Couper(Titres[colonne], polices.Entete, LargeurTexte(colonne)), zone, polices.Entete, encre, Alignement.Centre);
        }

        // Groupe « Informations sur le Bénéficiaire » au-dessus des trois colonnes concernées.
        var gauche = Abscisses[ColService];
        var droite = Abscisses[ColNouveauBeneficiaire] + Largeurs[ColNouveauBeneficiaire];
        var zoneGroupe = new SKRect(gauche, haut, droite, haut + HauteurGroupe);
        canvas.DrawRect(zoneGroupe, trait);
        DessinerTexte(canvas, ["Informations sur le Bénéficiaire"], zoneGroupe, polices.Corps, encre, Alignement.Centre);

        foreach (var colonne in new[] { ColService, ColMontantBeneficiaire, ColNouveauBeneficiaire })
        {
            var zone = new SKRect(Abscisses[colonne], haut + HauteurGroupe, Abscisses[colonne] + Largeurs[colonne], haut + HauteurEntete);
            canvas.DrawRect(zone, trait);
            DessinerTexte(canvas, Couper(Titres[colonne], polices.Entete, LargeurTexte(colonne)), zone, polices.Entete, encre, Alignement.Centre);
        }
    }

    private static void DessinerLigne(
        SKCanvas canvas, LigneMiseEnPage ligne, float haut, Polices polices, SKPaint encre, SKPaint trait)
    {
        foreach (var colonne in ColonnesFusionnees)
        {
            var zone = new SKRect(Abscisses[colonne], haut, Abscisses[colonne] + Largeurs[colonne], haut + ligne.Hauteur);
            canvas.DrawRect(zone, trait);
            DessinerTexte(canvas, ligne.Textes[colonne], zone, polices.Corps, encre, Alignements[colonne]);
        }

        var y = haut;
        foreach (var sousLigne in ligne.SousLignes)
        {
            var bas = y + sousLigne.Hauteur;

            var zoneService = new SKRect(Abscisses[ColService], y, Abscisses[ColService] + Largeurs[ColService], bas);
            canvas.DrawRect(zoneService, trait);
            DessinerTexte(canvas, sousLigne.Service, zoneService, polices.Corps, encre, Alignements[ColService]);

            var zoneMontant = new SKRect(Abscisses[ColMontantBeneficiaire], y, Abscisses[ColMontantBeneficiaire] + Largeurs[ColMontantBeneficiaire], bas);
            canvas.DrawRect(zoneMontant, trait);
            DessinerTexte(canvas, [sousLigne.Montant], zoneMontant, polices.Corps, encre, Alignements[ColMontantBeneficiaire]);

            var zoneNouveau = new SKRect(Abscisses[ColNouveauBeneficiaire], y, Abscisses[ColNouveauBeneficiaire] + Largeurs[ColNouveauBeneficiaire], bas);
            canvas.DrawRect(zoneNouveau, trait);
            DessinerTexte(canvas, [sousLigne.Nouveau], zoneNouveau, polices.Corps, encre, Alignements[ColNouveauBeneficiaire]);

            y = bas;
        }
    }

    private static void DessinerSignature(SKCanvas canvas, float haut, Polices polices, SKPaint encre)
    {
        var x = Marge + (LargeurUtile * 0.66f);

        canvas.DrawText("Fait à ____________________________, le __/__/____", x, haut + 8f, polices.Titre, encre);
        canvas.DrawText("LA PERSONNE RESPONSABLE DES MARCHES PUBLICS", x, haut + 30f, polices.Titre, encre);
    }

    /// <summary>Dessine des lignes de texte centrées verticalement dans une zone, avec l'alignement horizontal voulu.</summary>
    private static void DessinerTexte(
        SKCanvas canvas, IReadOnlyList<string> lignes, SKRect zone, SKFont police, SKPaint encre, Alignement alignement)
    {
        if (lignes.Count == 0)
        {
            return;
        }

        var hauteurLigne = police.Size * 1.25f;
        var debut = zone.Top + ((zone.Height - (lignes.Count * hauteurLigne)) / 2f);

        for (var index = 0; index < lignes.Count; index++)
        {
            var texte = lignes[index];
            if (texte.Length == 0)
            {
                continue;
            }

            var largeur = police.MeasureText(texte);
            var x = alignement switch
            {
                Alignement.Centre => zone.Left + ((zone.Width - largeur) / 2f),
                Alignement.Droite => zone.Right - RemplissageCellule - largeur,
                _ => zone.Left + RemplissageCellule
            };

            var baseline = debut + (index * hauteurLigne) + (police.Size * 0.95f);
            canvas.DrawText(texte, x, baseline, police, encre);
        }
    }

    // ---------- Texte ----------

    /// <summary>Coupe un texte en lignes qui tiennent dans la largeur donnée (retours à la ligne <c>\n</c> respectés).</summary>
    private static List<string> Couper(string? texte, SKFont police, float largeur)
    {
        var lignes = new List<string>();

        foreach (var paragraphe in (texte ?? string.Empty).Split('\n'))
        {
            var courante = string.Empty;

            foreach (var motBrut in paragraphe.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                foreach (var mot in DecouperMotTropLong(motBrut, police, largeur))
                {
                    var essai = courante.Length == 0 ? mot : $"{courante} {mot}";
                    if (courante.Length > 0 && police.MeasureText(essai) > largeur)
                    {
                        lignes.Add(courante);
                        courante = mot;
                    }
                    else
                    {
                        courante = essai;
                    }
                }
            }

            lignes.Add(courante);
        }

        return lignes;
    }

    /// <summary>Un mot plus large que la cellule est coupé au caractère près, pour ne jamais déborder.</summary>
    private static IEnumerable<string> DecouperMotTropLong(string mot, SKFont police, float largeur)
    {
        if (police.MeasureText(mot) <= largeur)
        {
            yield return mot;
            yield break;
        }

        var morceau = string.Empty;
        foreach (var caractere in mot)
        {
            if (morceau.Length > 0 && police.MeasureText(morceau + caractere) > largeur)
            {
                yield return morceau;
                morceau = string.Empty;
            }

            morceau += caractere;
        }

        if (morceau.Length > 0)
        {
            yield return morceau;
        }
    }

    private static string Montant(decimal valeur)
        => valeur.ToString("N2", CultureInfo.InvariantCulture).Replace(',', ' ');

    private static string Date(DateOnly? date)
        => date?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? string.Empty;

    private static string ComptesAffiches(string? comptes)
        => string.IsNullOrWhiteSpace(comptes)
            ? string.Empty
            : string.Join(" ET ", comptes.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private static string MiseAJourAffichee(PpmEntete entete)
    {
        var date = entete.DateDerniereMAJ?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        var numero = entete.NumDerniereMAJ?.Trim();

        if (!string.IsNullOrEmpty(numero) && date is not null)
        {
            return $"{numero} du {date}";
        }

        return date ?? numero ?? string.Empty;
    }

    private static float LargeurTexte(int colonne) => Largeurs[colonne] - (2 * RemplissageCellule);

    private static float[] CalculerAbscisses()
    {
        var abscisses = new float[Largeurs.Length];
        var x = Marge;
        for (var colonne = 0; colonne < Largeurs.Length; colonne++)
        {
            abscisses[colonne] = x;
            x += Largeurs[colonne];
        }

        return abscisses;
    }

    private static SKTypeface ChargerPolice(SKFontStyle style)
        => SKTypeface.FromFamilyName("Arial", style) ?? SKTypeface.Default;

    // ---------- Types internes ----------

    private sealed class SousLigne(IReadOnlyList<string> service, string montant, string nouveau, float hauteur)
    {
        public IReadOnlyList<string> Service { get; } = service;

        public string Montant { get; } = montant;

        public string Nouveau { get; } = nouveau;

        public float Hauteur { get; set; } = hauteur;
    }

    private sealed record LigneMiseEnPage(
        IReadOnlyDictionary<int, IReadOnlyList<string>> Textes,
        IReadOnlyList<SousLigne> SousLignes,
        float Hauteur);

    private sealed class PageMiseEnPage
    {
        public List<LigneMiseEnPage> Lignes { get; } = new();

        public bool AvecSignature { get; set; }
    }

    private sealed class Polices : IDisposable
    {
        public SKFont Corps { get; } = new(Normale, 7f);

        public SKFont Entete { get; } = new(Grasse, 6f);

        public SKFont TitreDocument { get; } = new(Grasse, 12f);

        public SKFont Titre { get; } = new(Normale, 8f);

        public SKFont TitreGras { get; } = new(Grasse, 8f);

        public SKFont Pied { get; } = new(Normale, 6.5f);

        public void Dispose()
        {
            Corps.Dispose();
            Entete.Dispose();
            TitreDocument.Dispose();
            Titre.Dispose();
            TitreGras.Dispose();
            Pied.Dispose();
        }
    }
}
