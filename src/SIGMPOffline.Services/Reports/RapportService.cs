using System.Globalization;
using SIGMPOffline.Data.Repositories.Interfaces;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Services.Abstractions;
using SIGMPOffline.Services.Models;

namespace SIGMPOffline.Services.Reports;

/// <inheritdoc />
public sealed class RapportService : IRapportService
{
    private static readonly CultureInfo CultureFr = CultureInfo.GetCultureInfo("fr-FR");
    private readonly IUnitOfWork _uow;

    public RapportService(IUnitOfWork uow) => _uow = uow ?? throw new ArgumentNullException(nameof(uow));

    public async Task<IReadOnlyList<TableauRapport>> ListerRapportsAsync(CancellationToken cancellationToken = default)
    {
        var ppm = await _uow.Ppm.ListerAvecDetailsAsync(cancellationToken);
        var dao = await _uow.Dossiers.ListerAvecDetailsAsync(cancellationToken);
        var marches = await _uow.Marches.ListWithExecutionAsync(cancellationToken);

        var lignesPpm = ppm.SelectMany(entete => entete.Details.Select(detail =>
            (IReadOnlyList<string>)new[]
            {
                entete.AnneeExercice.ToString(CultureFr), entete.NumPPM, detail.NumPPMDetail,
                NatureLibelle(detail.NatureMarche), detail.ObjetProjet,
                detail.MontantEstimatif.ToString("0.##", CultureFr), ModeLibelle(detail.ModePassation),
                detail.SourceFinancement ?? string.Empty, detail.Comptes ?? string.Empty,
                Format(detail.DateLancementPrevue), Format(detail.DateOuverturePlisPrevue),
                Format(detail.DateAttributionPrevue), string.Join(", ", detail.Dossiers.Select(d => d.RefDossier)),
                string.Join(", ", detail.Dossiers.Where(d => d.Marche is not null).Select(d => d.Marche!.RefMarche))
            })).ToArray();

        var lignesDao = dao.Select(d => (IReadOnlyList<string>)new[]
        {
            d.RefDossier, d.NumPPMDetail, d.ObjetDossier, Format(DateOnly.FromDateTime(d.DateCreation)),
            d.CoutCahierCharges.ToString("0.##", CultureFr), d.MontantCaution.ToString("0.##", CultureFr),
            d.Candidats.Count.ToString(CultureFr), d.Acheteurs.Count.ToString(CultureFr), d.Marche?.RefMarche ?? string.Empty
        }).ToArray();

        var lignesMarches = marches.Select(m => (IReadOnlyList<string>)new[]
        {
            m.RefMarche, m.RefDossier, m.ObjetMarche, m.MontantHT.ToString("0.##", CultureFr),
            m.MontantTTC.ToString("0.##", CultureFr), m.DelaiExecutionJours.ToString(CultureFr),
            StatutLibelle(m.StatutExecution), m.Suivi?.RefTEF ?? string.Empty,
            Format(m.Suivi?.DateOS), Format(m.Suivi?.DateReceptionProvisoire),
            Format(m.Suivi?.DateReceptionDefinitive), Format(m.Suivi?.DateCloture)
        }).ToArray();

        return
        [
            new TableauRapport("Plan de passation (PPM)",
                ["Exercice", "N° PPM", "N° ligne", "Nature", "Objet", "Montant estimatif (Ar)", "Mode de passation", "Financement", "Comptes", "Lancement prévu", "Ouverture prévue", "Attribution prévue", "Dossiers DAO", "Marchés"], lignesPpm),
            new TableauRapport("Dossiers DAO", ["Référence DAO", "N° ligne PPM", "Objet", "Date de création", "Coût cahier des charges (Ar)", "Caution (Ar)", "Candidats", "Acheteurs", "Marché"], lignesDao),
            new TableauRapport("Marchés et exécution", ["Référence marché", "Référence DAO", "Objet", "Montant HT (Ar)", "Montant TTC (Ar)", "Délai (jours)", "Statut", "TEF", "Date OS", "Réception provisoire", "Réception définitive", "Clôture"], lignesMarches)
        ];
    }

    public async Task<IReadOnlyList<SyntheseAnnuelle>> ObtenirSyntheseAnnuelleAsync(CancellationToken cancellationToken = default)
    {
        var ppm = await _uow.Ppm.ListerAvecDetailsAsync(cancellationToken);
        var dao = await _uow.Dossiers.ListerAvecDetailsAsync(cancellationToken);
        var lignesParAnnee = ppm.SelectMany(e => e.Details.Select(d => (d.NumPPMDetail, e.AnneeExercice)))
            .ToDictionary(x => x.NumPPMDetail, x => x.AnneeExercice, StringComparer.OrdinalIgnoreCase);
        var marches = await _uow.Marches.ListWithExecutionAsync(cancellationToken);

        var annees = ppm.Select(e => e.AnneeExercice)
            .Concat(dao.Where(d => lignesParAnnee.ContainsKey(d.NumPPMDetail)).Select(d => lignesParAnnee[d.NumPPMDetail]))
            .Distinct().OrderByDescending(a => a).ToArray();

        return annees.Select(annee =>
        {
            var plans = ppm.Where(e => e.AnneeExercice == annee).ToArray();
            var lignes = plans.SelectMany(e => e.Details).ToArray();
            var refsLignes = lignes.Select(l => l.NumPPMDetail).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var daosAnnee = dao.Where(d => refsLignes.Contains(d.NumPPMDetail)).ToArray();
            var refsDaos = daosAnnee.Select(d => d.RefDossier).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var marchesAnnee = marches.Where(m => refsDaos.Contains(m.RefDossier)).ToArray();
            return new SyntheseAnnuelle(annee, plans.Length, lignes.Length,
                lignes.Sum(l => l.MontantEstimatif), daosAnnee.Length, marchesAnnee.Length,
                marchesAnnee.Sum(m => m.MontantTTC), marchesAnnee.Count(m => m.StatutExecution == SIGMPOffline.Domain.Enums.StatutExecution.Cloture));
        }).ToArray();
    }

    private static string NatureLibelle(SIGMPOffline.Domain.Enums.NatureMarche nature) => nature switch
    {
        SIGMPOffline.Domain.Enums.NatureMarche.Travaux => "Travaux",
        SIGMPOffline.Domain.Enums.NatureMarche.Fournitures => "Fournitures",
        SIGMPOffline.Domain.Enums.NatureMarche.Services => "Services",
        SIGMPOffline.Domain.Enums.NatureMarche.PrestationsIntellectuelles => "Prestations intellectuelles",
        _ => nature.ToString()
    };

    private static string ModeLibelle(SIGMPOffline.Domain.Enums.ModePassation mode) => mode switch
    {
        SIGMPOffline.Domain.Enums.ModePassation.AppelOffresOuvert => "Appel d'offres ouvert (DAO)",
        SIGMPOffline.Domain.Enums.ModePassation.AppelOffresRestreint => "Appel d'offres restreint (AOR)",
        SIGMPOffline.Domain.Enums.ModePassation.ConsultationPrix => "Consultation de prix (DCP)",
        SIGMPOffline.Domain.Enums.ModePassation.AppelManifestationInteret => "Appel à manifestation d'intérêt (AMI)",
        SIGMPOffline.Domain.Enums.ModePassation.AppelPrequalification => "Appel à préqualification (APQ)",
        _ => mode.ToString()
    };

    private static string StatutLibelle(SIGMPOffline.Domain.Enums.StatutExecution statut) => statut switch
    {
        SIGMPOffline.Domain.Enums.StatutExecution.NonDemarre => "Non démarré",
        SIGMPOffline.Domain.Enums.StatutExecution.EnCours => "En cours",
        SIGMPOffline.Domain.Enums.StatutExecution.ReceptionProvisoire => "Réception provisoire",
        SIGMPOffline.Domain.Enums.StatutExecution.ReceptionDefinitive => "Réception définitive",
        SIGMPOffline.Domain.Enums.StatutExecution.Cloture => "Clôturé",
        SIGMPOffline.Domain.Enums.StatutExecution.Resilie => "Résilié",
        SIGMPOffline.Domain.Enums.StatutExecution.Annule => "Annulé",
        _ => statut.ToString()
    };

    private static string Format(DateOnly? date) => date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;
}
