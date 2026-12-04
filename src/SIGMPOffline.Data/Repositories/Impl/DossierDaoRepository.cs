using Microsoft.EntityFrameworkCore;
using SIGMPOffline.Data.Repositories.Interfaces;
using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Data.Repositories.Impl;

/// <inheritdoc />
public class DossierDaoRepository : Repository<DossierDao>, IDossierDaoRepository
{
    public DossierDaoRepository(AppDbContext context) : base(context) { }

    /// <inheritdoc />
    public async Task<DossierDao?> GetWithCandidatsAsync(string refDossier, CancellationToken cancellationToken = default)
        => await Set
            .Include(x => x.Candidats)
            .ThenInclude(x => x.Entreprise)
            .FirstOrDefaultAsync(x => x.RefDossier == refDossier, cancellationToken);

    /// <inheritdoc />
    public async Task<DossierDao?> GetFullAsync(string refDossier, CancellationToken cancellationToken = default)
        => await Set
            .Include(x => x.PpmDetail)
            .Include(x => x.Acheteurs)
            .ThenInclude(x => x.Entreprise)
            .Include(x => x.Candidats)
            .ThenInclude(x => x.Entreprise)
            .Include(x => x.Marche)
            .FirstOrDefaultAsync(x => x.RefDossier == refDossier, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<DossierDao>> ListerAvecDetailsAsync(CancellationToken cancellationToken = default)
        => await Set
            .AsNoTracking()
            .Include(x => x.PpmDetail)
            .Include(x => x.Candidats)
            .ThenInclude(x => x.Entreprise)
            .Include(x => x.Acheteurs)
            .ThenInclude(x => x.Entreprise)
            .Include(x => x.Marche)
            .OrderByDescending(x => x.DateCreation)
            .ThenBy(x => x.RefDossier)
            .ToListAsync(cancellationToken);
}
