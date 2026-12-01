using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Services.Abstractions;

public interface IDocumentService
{
    Task<IReadOnlyList<DocumentJoint>> ListerAsync(string typeEntite, string reference, CancellationToken cancellationToken = default);
    Task<DocumentJoint> AjouterAsync(string typeEntite, string reference, string cheminFichier, CancellationToken cancellationToken = default);
    Task<DocumentJoint> ObtenirAsync(int idDocument, CancellationToken cancellationToken = default);
    Task SupprimerAsync(int idDocument, CancellationToken cancellationToken = default);
}
