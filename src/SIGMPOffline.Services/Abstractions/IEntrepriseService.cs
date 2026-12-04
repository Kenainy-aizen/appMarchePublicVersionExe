using SIGMPOffline.Domain.Common;
using SIGMPOffline.Domain.Entities;
using SIGMPOffline.Services.Models;

namespace SIGMPOffline.Services.Abstractions;

/// <summary>
/// Référentiel unique des entreprises : consultation, recherche et CRUD.
/// Les entreprises sont partagées entre les provinces.
/// </summary>
public interface IEntrepriseService
{
    /// <summary>Liste les entreprises, éventuellement filtrées par un terme de recherche.</summary>
    Task<IReadOnlyList<Entreprise>> ListerAsync(
        string? recherche = null,
        CancellationToken cancellationToken = default);

    /// <summary>Liste les entreprises avec le nombre de dossiers où elles sont utilisées.</summary>
    Task<IReadOnlyList<EntrepriseAvecUsages>> ListerAvecUsagesAsync(
        string? recherche = null,
        CancellationToken cancellationToken = default);

    /// <summary>Récupère une entreprise (lève si elle est absente).</summary>
    Task<Entreprise> ObtenirAsync(int idEntreprise, CancellationToken cancellationToken = default);

    /// <summary>Ajoute une entreprise après normalisation et validation.</summary>
    Task<Entreprise> AjouterAsync(Entreprise entreprise, CancellationToken cancellationToken = default);

    /// <summary>Modifie une entreprise existante après normalisation et validation.</summary>
    Task<Entreprise> ModifierAsync(Entreprise entreprise, CancellationToken cancellationToken = default);

    /// <summary>
    /// Supprime une entreprise. La suppression est refusée si elle est utilisée
    /// comme candidate, acheteuse ou titulaire d'un marché.
    /// </summary>
    Task SupprimerAsync(int idEntreprise, CancellationToken cancellationToken = default);

    /// <summary>Compte les utilisations d'une entreprise.</summary>
    Task<UsagesEntreprise> CompterUsagesAsync(int idEntreprise, CancellationToken cancellationToken = default);
}
