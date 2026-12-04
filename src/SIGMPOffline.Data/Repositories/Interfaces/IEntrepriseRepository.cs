using SIGMPOffline.Domain.Common;
using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Data.Repositories.Interfaces;

/// <summary>Accès au référentiel des entreprises.</summary>
public interface IEntrepriseRepository : IRepository<Entreprise>
{
    /// <summary>Recherche les entreprises par nom, STAT, NIF, email ou téléphone.</summary>
    Task<IReadOnlyList<Entreprise>> RechercherAsync(string? terme, CancellationToken cancellationToken = default);

    /// <summary>Indique si un numéro de statistique est déjà utilisé (comparaison insensible à la casse).</summary>
    Task<bool> NumStatUtiliseAsync(
        string numStat,
        int? idEntrepriseExclue = null,
        CancellationToken cancellationToken = default);

    /// <summary>Indique si un NIF est déjà utilisé (comparaison insensible à la casse).</summary>
    Task<bool> NumNifUtiliseAsync(
        string numNif,
        int? idEntrepriseExclue = null,
        CancellationToken cancellationToken = default);

    /// <summary>Compte les utilisations d'une entreprise (candidatures, achats, marchés, dossiers).</summary>
    Task<UsagesEntreprise> CompterUsagesAsync(int idEntreprise, CancellationToken cancellationToken = default);
}
