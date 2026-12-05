using Microsoft.EntityFrameworkCore;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Domain.Enums;

namespace SIGMPOffline.Data.Database;

/// <summary>
/// Insère un jeu de données de démonstration au premier lancement (base vide).
/// Idempotent : ne fait rien si des données existent déjà.
/// </summary>
public static class DbSeeder
{
    /// <summary>
    /// Rattache à la province indiquée les données créées avant l'introduction du
    /// multi-provinces (colonne <c>IdProvince</c> encore nulle). Sans cela, ces
    /// données resteraient invisibles et entreraient en conflit avec le jeu de
    /// démonstration sur les clés primaires.
    /// </summary>
    /// <returns>Le nombre d'entités rattachées.</returns>
    public static async Task<int> AdopterDonneesSansProvinceAsync(
        AppDbContext context,
        int idProvince,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var ppmExistants = await context.PpmEntetes.IgnoreQueryFilters()
            .Where(e => e.IdProvince == null)
            .ToListAsync(cancellationToken);
        foreach (var entete in ppmExistants)
        {
            entete.IdProvince = idProvince;
        }

        var dossiersExistants = await context.DossiersDao.IgnoreQueryFilters()
            .Where(e => e.IdProvince == null)
            .ToListAsync(cancellationToken);
        foreach (var dossier in dossiersExistants)
        {
            dossier.IdProvince = idProvince;
        }

        var marchesExistants = await context.Marches.IgnoreQueryFilters()
            .Where(e => e.IdProvince == null)
            .ToListAsync(cancellationToken);
        foreach (var marche in marchesExistants)
        {
            marche.IdProvince = idProvince;
        }

        var total = ppmExistants.Count + dossiersExistants.Count + marchesExistants.Count;
        if (total > 0)
        {
            await context.SaveChangesAsync(cancellationToken);
        }

        return total;
    }

    /// <summary>Sème les données de démo. Retourne <c>true</c> si des données ont été créées.</summary>
    public static async Task<bool> SeedAsync(AppDbContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (await context.PpmEntetes.AnyAsync(cancellationToken))
        {
            return false; // Déjà initialisé.
        }

        var entete = new PpmEntete
        {
            NumPPM = "PPM-2026",
            AnneeExercice = 2026,
            AutoriteContractante = "PRMP - Ministère de l'Équipement",
            DateElaboration = new DateOnly(2025, 11, 15),
            DateDerniereMAJ = DateTime.Now,
            NumDerniereMAJ = "MAJ-01"
        };

        entete.Details.Add(new PpmDetail
        {
            NumPPMDetail = "2026-001",
            NatureMarche = NatureMarche.Travaux,
            ObjetProjet = "Réhabilitation de la route RN-15 (30 km)",
            MontantEstimatif = 2_500_000_000m,
            ModePassation = ModePassation.AppelOffresOuvert,
            SourceFinancement = "Budget National"
        });

        entete.Details.Add(new PpmDetail
        {
            NumPPMDetail = "2026-002",
            NatureMarche = NatureMarche.Fournitures,
            ObjetProjet = "Acquisition de 20 véhicules 4x4",
            MontantEstimatif = 850_000_000m,
            ModePassation = ModePassation.AppelOffresOuvert,
            SourceFinancement = "Budget National"
        });

        entete.Details.Add(new PpmDetail
        {
            NumPPMDetail = "2026-003",
            NatureMarche = NatureMarche.PrestationsIntellectuelles,
            ObjetProjet = "Audit technique du parc informatique",
            MontantEstimatif = 45_000_000m,
            ModePassation = ModePassation.ConsultationPrix,
            SourceFinancement = "Bailleur"
        });

        context.PpmEntetes.Add(entete);

        // ---- Référentiel des entreprises (saisies une seule fois) ----
        var routes = NouvelleEntreprise(
            "STAT-1001", "NIF-1001", "ENTREPRISE ROUTES SA",
            "Lot II A 12, Antananarivo", "+261 34 12 345 67", "contact@routes.mg");
        var btp = NouvelleEntreprise(
            "STAT-1002", "NIF-1002", "BTP CONSTRUCTIONS SARL",
            "Lot III B 45, Antananarivo", "+261 33 45 678 90", "contact@btp-constructions.mg");
        var genie = NouvelleEntreprise(
            "STAT-1003", "NIF-1003", "TRAVAUX & GENIE CIVIL",
            "Route d'Ankorondrano, Antananarivo", "+261 32 11 222 33", "contact@tgc.mg");
        var auto = NouvelleEntreprise(
            "STAT-2001", "NIF-2001", "AUTO DISTRIBUTION SA",
            "Zone industrielle Forello, Tanjombato", "+261 34 98 765 43", "contact@auto-distribution.mg");
        var conseil = NouvelleEntreprise(
            "STAT-3001", "NIF-3001", "CONSEIL & SYSTEMES",
            "Immeuble Tsaralalàna, Antananarivo", "+261 38 12 345 67", "contact@conseil-systemes.mg");

        context.Entreprises.AddRange(routes, btp, genie, auto, conseil);

        // ---- Marché 1 : en retard (OS ancien, non clôturé) ----
        var dos1 = NouveauDossier("DAO-2026-001", "2026-001", new DateTime(2026, 1, 10),
            "DAO réhabilitation RN-15", 500_000m, 25_000_000m);

        dos1.Candidats.Add(nouveauCandidat(routes, 2_350_000_000m, retenu: true));
        dos1.Candidats.Add(nouveauCandidat(btp, 2_480_000_000m, retenu: false));
        dos1.Candidats.Add(nouveauCandidat(genie, 2_600_000_000m, retenu: false));

        // Acheteurs (ayant acquis le cahier des charges) ; le titulaire du marché en fait partie.
        dos1.Acheteurs.Add(nouvelAcheteur(routes, new DateTime(2026, 1, 5)));
        dos1.Acheteurs.Add(nouvelAcheteur(btp, new DateTime(2026, 1, 6)));
        dos1.Acheteurs.Add(nouvelAcheteur(genie, new DateTime(2026, 1, 7)));

        var m1 = new Marche
        {
            RefMarche = "M-2026-001",
            RefDossier = "DAO-2026-001",
            ObjetMarche = "Réhabilitation de la route RN-15 (30 km)",
            MontantHT = 2_350_000_000m,
            DelaiExecutionJours = 120,
            StatutExecution = StatutExecution.EnCours,
            Titulaire = routes,
            Suivi = new SuiviExecution
            {
                RefMarche = "M-2026-001",
                RefTEF = "TEF-2026-0001",
                DateOS = new DateOnly(2026, 1, 20)
            }
        };
        m1.Elements.Add(nouvelElement("EL-001", "M-2026-001", "Terrassement général", 45_000m, 30_000m, "m3"));
        m1.Elements.Add(nouvelElement("EL-002", "M-2026-001", "Couche de base grave concassée", 32_000m, 25_000m, "m3"));
        m1.Elements.Add(nouvelElement("EL-003", "M-2026-001", "Revêtement bitumineux", 58_000m, 18_000m, "m2"));
        m1.Avenants.Add(new Avenant
        {
            RefMarche = "M-2026-001",
            NumAvenant = "AV-01",
            Motif = "Travaux supplémentaires (assainissement)",
            VariationMontant = 120_000_000m,
            ProlongationDelaiJours = 30,
            DateAvenant = new DateOnly(2026, 4, 15)
        });
        dos1.Marche = m1;
        context.DossiersDao.Add(dos1);

        // ---- Marché 2 : en cours, dans les délais ----
        var dos2 = NouveauDossier("DAO-2026-002", "2026-002", new DateTime(2026, 6, 5),
            "DAO acquisition véhicules", 200_000m, 10_000_000m);

        dos2.Candidats.Add(nouveauCandidat(auto, 812_000_000m, retenu: true));
        dos2.Acheteurs.Add(nouvelAcheteur(auto, new DateTime(2026, 6, 1)));

        var m2 = new Marche
        {
            RefMarche = "M-2026-002",
            RefDossier = "DAO-2026-002",
            ObjetMarche = "Acquisition de 20 véhicules 4x4",
            MontantHT = 812_000_000m,
            DelaiExecutionJours = 180,
            StatutExecution = StatutExecution.EnCours,
            Titulaire = auto,
            Suivi = new SuiviExecution
            {
                RefMarche = "M-2026-002",
                RefTEF = "TEF-2026-0002",
                DateOS = new DateOnly(2026, 9, 1)
            }
        };
        m2.Elements.Add(nouvelElement("EL-101", "M-2026-002", "Véhicule 4x4 pick-up", 40_600_000m, 20m, "unité"));
        dos2.Marche = m2;
        context.DossiersDao.Add(dos2);

        // ---- Marché 3 : clôturé ----
        var dos3 = NouveauDossier("DAO-2026-003", "2026-003", new DateTime(2026, 1, 25),
            "DAO audit informatique", 100_000m, 2_000_000m);

        dos3.Candidats.Add(nouveauCandidat(conseil, 43_000_000m, retenu: true));
        dos3.Acheteurs.Add(nouvelAcheteur(conseil, new DateTime(2026, 1, 20)));

        var m3 = new Marche
        {
            RefMarche = "M-2026-003",
            RefDossier = "DAO-2026-003",
            ObjetMarche = "Audit technique du parc informatique",
            MontantHT = 43_000_000m,
            DelaiExecutionJours = 60,
            StatutExecution = StatutExecution.Cloture,
            Titulaire = conseil,
            Suivi = new SuiviExecution
            {
                RefMarche = "M-2026-003",
                RefTEF = "TEF-2026-0003",
                DateOS = new DateOnly(2026, 2, 1),
                DateReceptionProvisoire = new DateOnly(2026, 3, 25),
                DateReceptionDefinitive = new DateOnly(2026, 4, 20),
                EstCloture = true,
                DateCloture = new DateOnly(2026, 5, 10)
            }
        };
        m3.Elements.Add(nouvelElement("EL-201", "M-2026-003", "Audit et rapport", 43_000_000m, 1m, "forfait"));
        dos3.Marche = m3;
        context.DossiersDao.Add(dos3);

        await context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static DossierDao NouveauDossier(
        string reference,
        string numPpmDetail,
        DateTime dateCreation,
        string objet,
        decimal coutCahierCharges,
        decimal montantCaution)
        => new()
        {
            RefDossier = reference,
            NumPPMDetail = numPpmDetail,
            DateCreation = dateCreation,
            ObjetDossier = objet,
            CoutCahierCharges = coutCahierCharges,
            MontantCaution = montantCaution
        };

    private static Entreprise NouvelleEntreprise(
        string numStat,
        string numNif,
        string raisonSociale,
        string adresse,
        string telephone,
        string email)
        => new()
        {
            NumStat = numStat,
            NumNIF = numNif,
            RaisonSociale = raisonSociale,
            Adresse = adresse,
            Telephone = telephone,
            Email = email
        };

    private static AcheteurDao nouvelAcheteur(Entreprise entreprise, DateTime dateAchat)
        => new()
        {
            Entreprise = entreprise,
            DateAchat = dateAchat
        };

    private static Candidat nouveauCandidat(
        Entreprise entreprise,
        decimal montantOffre,
        bool retenu)
        => new()
        {
            Entreprise = entreprise,
            MontantOffre = montantOffre,
            EstRetenu = retenu
        };

    private static ElementMarche nouvelElement(
        string code,
        string refMarche,
        string libelle,
        decimal prixUnitaire,
        decimal quantite,
        string unite)
        => new()
        {
            CodeElement = code,
            RefMarche = refMarche,
            Libelle = libelle,
            PrixUnitaire = prixUnitaire,
            Quantite = quantite,
            Unite = unite
        };
}
