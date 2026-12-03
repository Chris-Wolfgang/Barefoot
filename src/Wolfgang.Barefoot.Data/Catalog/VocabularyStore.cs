using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Catalog;

namespace Wolfgang.Barefoot.Data.Catalog;

/// <summary>
/// The room vocabularies as they were discovered, from the database (DESIGN §7).
/// </summary>
public sealed class VocabularyStore : IVocabularyStore
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes the store.
    /// </summary>
    /// <param name="context">The database.</param>
    public VocabularyStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<SeenVocabularyValue>> ReadValuesAsync(VocabularyKind? kind, CancellationToken cancellationToken)
    {
        var values = await _context
            .VocabularyValues
            .AsNoTracking()
            .Where(value => kind == null || value.Kind == kind)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return values
            .OrderBy(value => value.Kind)
            .ThenBy(value => value.Value, StringComparer.Ordinal)
            .Select(value => new SeenVocabularyValue(value.Id, value.Kind, value.Value, value.LastSeenUtc))
            .ToList();
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<DateTimeOffset>> ReadRunStartsAsync(CancellationToken cancellationToken)
    {
        var starts = await _context
            .Runs
            .AsNoTracking()
            .Where(run => run.Status != RunStatus.Failed)
            .Select(run => run.StartedUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return starts;
    }
}
