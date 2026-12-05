using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Domain.Enums;
using SIGMPOffline.Services.Dao;
using SIGMPOffline.Services.Entreprises;
using SIGMPOffline.Services.Marches;
using SIGMPOffline.Services.Ppm;
using SIGMPOffline.Services.Tests.Infrastructure;

namespace SIGMPOffline.Services.Tests.Infrastructure;

/// <summary>Construit un graphe complet PPM → DAO → Marché pour les tests.</summary>
public static class GraphSeeder
{
    /// <summary>
    /// Crée la chaîne complète (PPM → détail → dossier → candidat retenu → marché).
    /// Les identifiants dérivent de <paramref name="refMarche"/> pour rester uniques
    /// lorsqu'on sème plusieurs marchés dans la même base.
    /// </summary>
    public static async Task<string> SeedMarcheAsync(
        TestDatabase db,
        string refMarche = "M-001",
        int delaiJours = 30)
    {
        var ppm = new PpmService(db.UnitOfWork);
        var dao = new DossierDaoService(db.UnitOfWork);
        var marches = new MarcheService(db.UnitOfWork);
        var entreprises = new EntrepriseService(db.UnitOfWork);

        var numPpm = $"PPM-{refMarche}";
        var numDetail = $"D-{refMarche}";
        var refDossier = $"DOS-{refMarche}";

        await ppm.CreerAsync(new PpmEntete
        {
            NumPPM = numPpm,
            AnneeExercice = 2026,
            AutoriteContractante = "PRMP Test",
            DateElaboration = new DateOnly(2026, 1, 1)
        });

        await ppm.AjouterDetailAsync(numPpm, new PpmDetail
        {
            NumPPMDetail = numDetail,
            NatureMarche = NatureMarche.Travaux,
            ObjetProjet = "Réhabilitation route",
            MontantEstimatif = 1_000_000m,
            ModePassation = ModePassation.AppelOffresOuvert
        });

        await dao.CreerAsync(new DossierDao
        {
            RefDossier = refDossier,
            NumPPMDetail = numDetail,
            ObjetDossier = "DAO réhabilitation route",
            CoutCahierCharges = 50_000m,
            MontantCaution = 100_000m
        });

        var entreprise = await entreprises.AjouterAsync(new Entreprise
        {
            NumStat = $"STAT-{refMarche}",
            NumNIF = $"NIF-{refMarche}",
            RaisonSociale = "ACME BTP",
            Telephone = "034 12 345 67",
            Email = "contact@acme-btp.mg"
        });

        // L'acheteur titulaire et le candidat partagent la même entreprise du référentiel.
        // L'achat du cahier des charges précède nécessairement la candidature.
        await dao.AjouterAcheteurAsync(
            refDossier, entreprise.IdEntreprise, new DateTime(2026, 1, 5));

        var candidat = await dao.AjouterCandidatAsync(
            refDossier, entreprise.IdEntreprise, 900_000m);

        await dao.DesignerRetenuAsync(refDossier, candidat.IdCandidat);

        await marches.CreerDepuisDossierAsync(new Marche
        {
            RefMarche = refMarche,
            RefDossier = refDossier,
            ObjetMarche = "Réhabilitation route bitumée",
            MontantHT = 900_000m,
            DelaiExecutionJours = delaiJours,
            IdEntrepriseTitulaire = entreprise.IdEntreprise
        });

        return refMarche;
    }
}
