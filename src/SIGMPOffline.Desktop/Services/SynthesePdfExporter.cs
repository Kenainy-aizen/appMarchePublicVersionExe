using System.Globalization;
using SIGMPOffline.Domain.Common;
using SIGMPOffline.Services.Models;
using SkiaSharp;

namespace SIGMPOffline.Desktop.Services;

/// <summary>
/// Écrit la synthèse du tableau de bord au format PDF (A4 portrait) pour impression en réunion de la CRM :
/// indicateurs, graphiques de consommation budgétaire, alertes d'avenants et marchés en retard.
/// </summary>
public static class SynthesePdfExporter
{
    private const float LargeurPage = 595.28f;
    private const float HauteurPage = 841.89f;
    private const float Marge = 36f;
    private const float LargeurUtile = LargeurPage - (2 * Marge);
    private const float LimiteBas = HauteurPage - Marge - 12f;
    private const int NombreServicesAffiches = 8;
    private const int NombreRetardsAffiches = 15;

    private static readonly SKTypeface Normale = SKTypeface.FromFamilyName("Arial", SKFontStyle.Normal) ?? SKTypeface.Default;
    private static readonly SKTypeface Grasse = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold) ?? SKTypeface.Default;

    private static readonly SKColor CouleurPrevu = new(0x4A, 0x7F, 0xB5);
    private static readonly SKColor CouleurEngage = new(0x2E, 0x9E, 0x6B);
    private static readonly SKColor CouleurOrange = new(0xE0, 0x8A, 0x1E);
    private static readonly SKColor CouleurRouge = new(0xC6, 0x3B, 0x3B);

    /// <summary>Écrit le PDF de synthèse.</summary>
    public static void Ecrire(string chemin, SyntheseTableauDeBord synthese)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chemin);
        ArgumentNullException.ThrowIfNull(synthese);

        using var flux = File.Create(chemin);
        using var document = SKDocument.CreatePdf(flux, new SKDocumentPdfMetadata
        {
            Title = "Synthèse du tableau de bord",
            Creator = "SIGMP Offline"
        });

        using var rédacteur = new Redacteur(document);

        rédacteur.Titre("SYNTHÈSE DU TABLEAU DE BORD");
        rédacteur.Ligne(
            $"Commission Régionale des Marchés  ·  Exercice : {synthese.Exercice}  ·  Statut : {synthese.Statut}  ·  Édité le {synthese.DateEdition:dd/MM/yyyy HH:mm}",
            rédacteur.PetitGris);
        rédacteur.Espace(10f);

        DessinerIndicateurs(rédacteur, synthese.Kpi);

        DessinerGraphique(rédacteur, "Consommation budgétaire par trimestre", synthese.ParTrimestre);
        DessinerGraphique(rédacteur, "Consommation budgétaire par service bénéficiaire", LimiterServices(synthese.ParService));
        DessinerGraphique(rédacteur, "Ventilation par nature de marché", synthese.ParNature);

        DessinerAvenants(rédacteur, synthese.Avenants);
        DessinerRetards(rédacteur, synthese.Retards);

        rédacteur.Terminer();
        document.Close();
    }

    private static IReadOnlyList<ConsommationBudgetaire> LimiterServices(IReadOnlyList<ConsommationBudgetaire> services)
    {
        if (services.Count <= NombreServicesAffiches)
        {
            return services;
        }

        var visibles = services.Take(NombreServicesAffiches).ToList();
        var autres = services.Skip(NombreServicesAffiches).ToList();
        visibles.Add(new ConsommationBudgetaire(
            "Autres services",
            autres.Sum(service => service.Previsionnel),
            autres.Sum(service => service.Engage)));
        return visibles;
    }

    private static void DessinerIndicateurs(Redacteur r, DashboardKpi kpi)
    {
        r.SousTitre("Indicateurs clés");
        r.Assurer(52f);

        (string Libelle, string Valeur)[] cases =
        [
            ("Marchés", kpi.TotalMarches.ToString(CultureInfo.InvariantCulture)),
            ("En cours", kpi.MarchesEnCours.ToString(CultureInfo.InvariantCulture)),
            ("Clôturés", kpi.MarchesClotures.ToString(CultureInfo.InvariantCulture)),
            ("En réception", kpi.MarchesEnReception.ToString(CultureInfo.InvariantCulture)),
            ("En retard", kpi.MarchesEnRetard.ToString(CultureInfo.InvariantCulture)),
            ("Non démarrés", kpi.MarchesNonDemarres.ToString(CultureInfo.InvariantCulture))
        ];

        var largeur = (LargeurUtile - (5 * 6f)) / 6f;
        for (var index = 0; index < cases.Length; index++)
        {
            var zone = new SKRect(Marge + (index * (largeur + 6f)), r.Y, Marge + (index * (largeur + 6f)) + largeur, r.Y + 42f);
            r.Canvas.DrawRect(zone, r.Trait);
            r.Texte(cases[index].Valeur, zone.Left + 6f, zone.Top + 20f, r.GrasGrand);
            r.Texte(cases[index].Libelle, zone.Left + 6f, zone.Top + 34f, r.PetitGris);
        }

        r.Avancer(48f);
        r.Ligne($"Taux de clôture : {kpi.TauxCloture.ToString("0.#", CultureInfo.GetCultureInfo("fr-FR"))} %", r.Corps);
        r.Espace(8f);
    }

    private static void DessinerGraphique(Redacteur r, string titre, IReadOnlyList<ConsommationBudgetaire> lignes)
    {
        r.SousTitre(titre);

        if (lignes.Count == 0 || lignes.All(ligne => ligne.Previsionnel == 0 && ligne.Engage == 0))
        {
            r.Ligne("Aucune donnée pour ces filtres.", r.PetitGris);
            r.Espace(8f);
            return;
        }

        // Légende
        r.Assurer(16f);
        r.Canvas.DrawRect(new SKRect(Marge, r.Y, Marge + 8f, r.Y + 8f), r.Remplissage(CouleurPrevu));
        r.Texte("Prévisionnel (PPM)", Marge + 12f, r.Y + 7f, r.PetitGris);
        r.Canvas.DrawRect(new SKRect(Marge + 110f, r.Y, Marge + 118f, r.Y + 8f), r.Remplissage(CouleurEngage));
        r.Texte("Engagé (marchés, avenants inclus)", Marge + 122f, r.Y + 7f, r.PetitGris);
        r.Avancer(16f);

        var maximum = (float)Math.Max(1m, lignes.Max(ligne => Math.Max(ligne.Previsionnel, ligne.Engage)));
        const float largeurLibelle = 120f;
        const float largeurValeurs = 160f;
        var largeurBarres = LargeurUtile - largeurLibelle - largeurValeurs - 12f;

        foreach (var ligne in lignes)
        {
            r.Assurer(24f);

            r.Texte(Ajuster(ligne.Libelle, r.Corps, largeurLibelle - 4f), Marge, r.Y + 12f, r.Corps);

            var xBarres = Marge + largeurLibelle;
            var largeurPrevu = largeurBarres * (float)ligne.Previsionnel / maximum;
            var largeurEngage = largeurBarres * (float)ligne.Engage / maximum;
            r.Canvas.DrawRect(new SKRect(xBarres, r.Y + 3f, xBarres + Math.Max(largeurPrevu, 0.5f), r.Y + 10f), r.Remplissage(CouleurPrevu));
            r.Canvas.DrawRect(new SKRect(xBarres, r.Y + 12f, xBarres + Math.Max(largeurEngage, 0.5f), r.Y + 19f), r.Remplissage(CouleurEngage));

            var xValeurs = xBarres + largeurBarres + 12f;
            r.Texte(ligne.PrevisionnelAffiche, xValeurs, r.Y + 9f, r.PetitGris);
            r.Texte(ligne.EngageAffiche, xValeurs, r.Y + 18f, r.PetitGras);

            r.Avancer(24f);
        }

        r.Espace(8f);
    }

    private static void DessinerAvenants(Redacteur r, IReadOnlyList<AlerteAvenant> avenants)
    {
        r.SousTitre("Alertes de plafonnement des avenants");
        r.Ligne(
            $"Seuils : montant {SeuilsAvenants.SeuilMontantPourcent:0.#} %  ·  délai {SeuilsAvenants.SeuilDelaiPourcent:0.#} %  ·  « à surveiller » dès {SeuilsAvenants.RatioPreAlerte * 100m:0} % du seuil",
            r.PetitGris);
        r.Espace(4f);

        if (avenants.Count == 0)
        {
            r.Ligne("Aucun marché proche du plafond d'avenants.", r.PetitGris);
            r.Espace(8f);
            return;
        }

        float[] colonnes = [70f, 170f, 100f, 100f, 70f];
        string[] entetes = ["Marché", "Objet", "Montant", "Délai", "Niveau"];
        r.LigneTableau(entetes, colonnes, null, true);

        foreach (var avenant in avenants)
        {
            r.LigneTableau(
                [avenant.RefMarche, avenant.ObjetMarche,
                 $"+{avenant.PourcentageMontant.ToString("0.#", CultureInfo.GetCultureInfo("fr-FR"))} %",
                 $"+{avenant.PourcentageDelai.ToString("0.#", CultureInfo.GetCultureInfo("fr-FR"))} %",
                 avenant.LibelleNiveau],
                colonnes,
                avenant.EstDepassement ? CouleurRouge : CouleurOrange,
                false);
        }

        r.Espace(8f);
    }

    private static void DessinerRetards(Redacteur r, IReadOnlyList<AlerteRetard> retards)
    {
        r.SousTitre($"Marchés en retard ({retards.Count})");

        if (retards.Count == 0)
        {
            r.Ligne("Aucun marché en retard.", r.PetitGris);
            return;
        }

        float[] colonnes = [70f, 250f, 90f, 80f];
        r.LigneTableau(["Marché", "Objet", "Date limite", "Retard (j)"], colonnes, null, true);

        foreach (var retard in retards.Take(NombreRetardsAffiches))
        {
            r.LigneTableau(
                [retard.RefMarche, retard.ObjetMarche,
                 retard.DateLimite.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                 retard.JoursDeRetard.ToString(CultureInfo.InvariantCulture)],
                colonnes,
                null,
                false);
        }

        if (retards.Count > NombreRetardsAffiches)
        {
            r.Ligne($"… et {retards.Count - NombreRetardsAffiches} autre(s) marché(s) en retard (voir l'export Excel).", r.PetitGris);
        }
    }

    private static string Ajuster(string texte, SKFont police, float largeur)
    {
        if (police.MeasureText(texte) <= largeur)
        {
            return texte;
        }

        var coupe = texte;
        while (coupe.Length > 1 && police.MeasureText(coupe + "…") > largeur)
        {
            coupe = coupe[..^1];
        }

        return coupe + "…";
    }

    /// <summary>Curseur d'écriture : gère les pages, la position verticale et les styles de texte.</summary>
    private sealed class Redacteur : IDisposable
    {
        private readonly SKDocument _document;
        private readonly Dictionary<SKColor, SKPaint> _pinceaux = new();
        private int _numeroPage;

        public Redacteur(SKDocument document)
        {
            _document = document;
            Trait = new SKPaint { Color = new SKColor(0x99, 0x99, 0x99), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 0.6f };
            Encre = new SKPaint { Color = SKColors.Black, IsAntialias = true, Style = SKPaintStyle.Fill };
            Gris = new SKPaint { Color = new SKColor(0x66, 0x66, 0x66), IsAntialias = true, Style = SKPaintStyle.Fill };
            Corps = new SKFont(Normale, 8f);
            PetitGris = new SKFont(Normale, 7f);
            PetitGras = new SKFont(Grasse, 7f);
            GrasMoyen = new SKFont(Grasse, 10f);
            GrasGrand = new SKFont(Grasse, 14f);
            TitreDocument = new SKFont(Grasse, 16f);
            NouvellePage();
        }

        public SKCanvas Canvas { get; private set; } = null!;

        public float Y { get; private set; }

        public SKPaint Trait { get; }

        public SKPaint Encre { get; }

        public SKPaint Gris { get; }

        public SKFont Corps { get; }

        public SKFont PetitGris { get; }

        public SKFont PetitGras { get; }

        public SKFont GrasMoyen { get; }

        public SKFont GrasGrand { get; }

        public SKFont TitreDocument { get; }

        /// <summary>Pinceau de remplissage de la couleur demandée (mis en cache, libéré avec le rédacteur).</summary>
        public SKPaint Remplissage(SKColor couleur)
        {
            if (!_pinceaux.TryGetValue(couleur, out var pinceau))
            {
                pinceau = new SKPaint { Color = couleur, IsAntialias = true, Style = SKPaintStyle.Fill };
                _pinceaux[couleur] = pinceau;
            }

            return pinceau;
        }

        public void Avancer(float hauteur) => Y += hauteur;

        public void Espace(float hauteur) => Y += hauteur;

        /// <summary>Passe à une nouvelle page si la hauteur demandée ne tient plus.</summary>
        public void Assurer(float hauteur)
        {
            if (Y + hauteur > LimiteBas)
            {
                NouvellePage();
            }
        }

        public void Titre(string texte)
        {
            Texte(texte, Marge, Y + 16f, TitreDocument);
            Y += 24f;
        }

        public void SousTitre(string texte)
        {
            Assurer(36f);
            Texte(texte, Marge, Y + 10f, GrasMoyen);
            Canvas.DrawLine(Marge, Y + 14f, Marge + LargeurUtile, Y + 14f, Trait);
            Y += 22f;
        }

        public void Ligne(string texte, SKFont police)
        {
            Assurer(12f);
            Texte(texte, Marge, Y + 8f, police);
            Y += 12f;
        }

        public void Texte(string texte, float x, float baseline, SKFont police)
            => Canvas.DrawText(texte, x, baseline, police, police == PetitGris ? Gris : Encre);

        /// <summary>Ligne de tableau ; <paramref name="couleurNiveau"/> colore la dernière cellule (indicateur orange/rouge).</summary>
        public void LigneTableau(string[] cellules, float[] colonnes, SKColor? couleurNiveau, bool entete)
        {
            const float hauteur = 14f;
            Assurer(hauteur);

            var x = Marge;
            var police = entete ? PetitGras : Corps;

            for (var index = 0; index < cellules.Length; index++)
            {
                var zone = new SKRect(x, Y, x + colonnes[index], Y + hauteur);
                Canvas.DrawRect(zone, Trait);

                var derniere = index == cellules.Length - 1;
                if (couleurNiveau is { } couleur && derniere && !entete)
                {
                    Canvas.DrawRect(zone, Remplissage(couleur));
                    Canvas.DrawText(Ajuster(cellules[index], PetitGras, colonnes[index] - 6f), x + 3f, Y + 10f, PetitGras, Remplissage(SKColors.White));
                }
                else
                {
                    Canvas.DrawText(Ajuster(cellules[index], police, colonnes[index] - 6f), x + 3f, Y + 10f, police, Encre);
                }

                x += colonnes[index];
            }

            Y += hauteur;
        }

        public void Terminer() => FermerPage();

        public void Dispose()
        {
            Trait.Dispose();
            Encre.Dispose();
            Gris.Dispose();
            Corps.Dispose();
            PetitGris.Dispose();
            PetitGras.Dispose();
            GrasMoyen.Dispose();
            GrasGrand.Dispose();
            TitreDocument.Dispose();
            foreach (var pinceau in _pinceaux.Values)
            {
                pinceau.Dispose();
            }
        }

        private void NouvellePage()
        {
            FermerPage();
            _numeroPage++;
            Canvas = _document.BeginPage(LargeurPage, HauteurPage);
            Y = Marge;
        }

        private void FermerPage()
        {
            if (_numeroPage == 0 || Canvas is null)
            {
                return;
            }

            var pied = $"Page {_numeroPage}";
            Canvas.DrawText(pied, LargeurPage - Marge - PetitGris.MeasureText(pied), HauteurPage - Marge + 4f, PetitGris, Gris);
            _document.EndPage();
            Canvas = null!;
        }
    }
}
