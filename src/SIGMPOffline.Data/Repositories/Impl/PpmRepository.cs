using Microsoft.EntityFrameworkCore;
using SIGMPOffline.Data.Repositories.Interfaces;
using SIGMPOffline.Domain.Entities;

namespace SIGMPOffline.Data.Repositories.Impl;

/// <inheritdoc />
public class PpmRepository : Repository<PpmEntete>, IPpmRepository
{
    public PpmRepository(AppDbContext context) : base(context) { }

    /// <inheritdoc />
    public async Task<PpmEntete?> GetWithDetailsAsync(string numPpm, CancellationToken cancellationToken = default)
        => await Set
            // Plusieurs collections sous Details : une requête séparée évite le produit cartésien.
            .AsSplitQuery()
            .Include(x => x.Details)
                .ThenInclude(x => x.Dossiers)
                .ThenInclude(x => x.Marche)
            .Include(x => x.Details)
                .ThenInclude(x => x.Beneficiaires)
            .Include(x => x.Province)
            .FirstOrDefaultAsync(x => x.NumPPM == numPpm, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<PpmEntete>> ListByAnneeAsync(int annee, CancellationToken cancellationToken = default)
        => await Set
            .AsNoTracking()
            .Include(x => x.Details)
            .Where(x => x.AnneeExercice == annee)
            .OrderByDescending(x => x.DateElaboration)
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<PpmEntete>> ListerAvecDetailsAsync(CancellationToken cancellationToken = default)
        => await Set
            .AsNoTracking()
            .Include(x => x.Details)
            .OrderByDescending(x => x.AnneeExercice)
            .ThenByDescending(x => x.DateElaboration)
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<PpmDetail>> ListerDetailsAvecBeneficiairesAsync(
        int? annee = null, CancellationToken cancellationToken = default)
    {
        var entetes = await Set
            .AsNoTracking()
            .Where(x => annee == null || x.AnneeExercice == annee)
            .Include(x => x.Details)
                .ThenInclude(x => x.Beneficiaires)
            .ToListAsync(cancellationToken);

        return entetes.SelectMany(x => x.Details).ToList();
    }
}
