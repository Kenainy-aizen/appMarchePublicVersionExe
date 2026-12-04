using Microsoft.EntityFrameworkCore;
using SIGMPOffline.Data.Repositories.Interfaces;
using SIGMPOffline.Domain.Common;
using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Data.Repositories.Impl;

/// <inheritdoc />
public class EntrepriseRepository : Repository<Entreprise>, IEntrepriseRepository
{
    public EntrepriseRepository(AppDbContext context) : base(context) { }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Entreprise>> RechercherAsync(
        string? terme,
        CancellationToken cancellationToken = default)
    {
        var requete = Set.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(terme))
        {
            var recherche = terme.Trim();
            requete = requete.Where(entreprise =>
                EF.Functions.Like(entreprise.RaisonSociale, $"%{recherche}%")
                || EF.Functions.Like(entreprise.NumStat, $"%{recherche}%")
                || EF.Functions.Like(entreprise.NumNIF, $"%{recherche}%")
                || (entreprise.Email != null && EF.Functions.Like(entreprise.Email, $"%{recherche}%"))
                || (entreprise.Telephone != null && EF.Functions.Like(entreprise.Telephone, $"%{recherche}%")));
        }

        return await requete
            .OrderBy(entreprise => entreprise.RaisonSociale)
            .ThenBy(entreprise => entreprise.NumStat)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> NumStatUtiliseAsync(
        string numStat,
        int? idEntrepriseExclue = null,
        CancellationToken cancellationToken = default)
    {
        var valeur = ReglesEntreprise.NormaliserNumStat(numStat);
        return await Set.AnyAsync(
            entreprise => entreprise.NumStat == valeur
                && (idEntrepriseExclue == null || entreprise.IdEntreprise != idEntrepriseExclue),
            cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> NumNifUtiliseAsync(
        string numNif,
        int? idEntrepriseExclue = null,
        CancellationToken cancellationToken = default)
    {
        var valeur = ReglesEntreprise.NormaliserNumNif(numNif);
        return await Set.AnyAsync(
            entreprise => entreprise.NumNIF == valeur
                && (idEntrepriseExclue == null || entreprise.IdEntreprise != idEntrepriseExclue),
            cancellationToken);
    }

    /// <inheritdoc />
    public async Task<UsagesEntreprise> CompterUsagesAsync(
        int idEntreprise,
        CancellationToken cancellationToken = default)
    {
        var candidats = await Context.Candidats.CountAsync(
            candidat => candidat.IdEntreprise == idEntreprise, cancellationToken);
        var acheteurs = await Context.AcheteursDao.CountAsync(
            acheteur => acheteur.IdEntreprise == idEntreprise, cancellationToken);
        var marches = await Context.Marches.CountAsync(
            marche => marche.IdEntrepriseTitulaire == idEntreprise, cancellationToken);

        var dossiersCandidats = Context.Candidats
            .Where(candidat => candidat.IdEntreprise == idEntreprise)
            .Select(candidat => candidat.RefDossier);
        var dossiersAcheteurs = Context.AcheteursDao
            .Where(acheteur => acheteur.IdEntreprise == idEntreprise)
            .Select(acheteur => acheteur.RefDossier);
        var dossiersMarches = Context.Marches
            .Where(marche => marche.IdEntrepriseTitulaire == idEntreprise)
            .Select(marche => marche.RefDossier);

        var dossiers = await dossiersCandidats
            .Union(dossiersAcheteurs)
            .Union(dossiersMarches)
            .Distinct()
            .CountAsync(cancellationToken);

        return new UsagesEntreprise(candidats, acheteurs, marches, dossiers);
    }
}
