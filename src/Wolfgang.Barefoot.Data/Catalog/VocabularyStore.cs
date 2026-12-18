using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Data.Paging;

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
    public async Task<Page<SeenVocabularyValue>> ListValuesAsync
    (
        VocabularyKind? kind,
        string? find,
        PageQuery query,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(query);

        var matching = _context
            .VocabularyValues
            .AsNoTracking()
            .Where(value => kind == null || value.Kind == kind);

        if (!string.IsNullOrWhiteSpace(find))
        {
            // Case is ignored, as for the airports and the resorts: both sides are made upper case.
            var text = find
                .Trim()
                .ToUpperInvariant();

            matching = matching.Where(value => value.Value.ToUpper().Contains(text));
        }

        // The total is counted once, for the first page; later pages carry it in their cursor.
        // Stryker disable once Conditional : PageSlice reads the total from the cursor whenever there is one, so counting on every page costs a query and changes nothing a test can see.
        var total = query.Cursor is null
            ? await matching.CountAsync(cancellationToken).ConfigureAwait(false)
            : 0;

        // Serves: one page of vocabulary values in text order. One vocabulary's list uses the unique
        // index on vocabulary_value (kind, value), where a text is one value. The list of all four
        // uses the index on (value, id), where the id breaks the ties.
        var fetched = await Keyset
            .FromCursor(matching, query, value => value.Value, value => value.Id)
            .Take(query.Size + 1)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return PageSlice.Of
        (
            query,
            fetched
                .Select(value => new SeenVocabularyValue(value.Id, value.Kind, value.Value, value.LastSeenUtc))
                .ToList(),
            total,
            value => (value.Value, value.Id)
        );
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
