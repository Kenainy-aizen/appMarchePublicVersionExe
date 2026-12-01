using SIGMPOffline.Services.Models;

namespace SIGMPOffline.Services.Abstractions;

/// <summary>Lecture des données métier pour les rapports et le calendrier.</summary>
public interface IRapportService
{
    Task<IReadOnlyList<TableauRapport>> ListerRapportsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SyntheseAnnuelle>> ObtenirSyntheseAnnuelleAsync(CancellationToken cancellationToken = default);
}
