using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Results;

namespace Wolfgang.Barefoot.Data.Results;

/// <summary>
/// The runs of the stored searches, read from the database for the Results screen
/// (DESIGN §12, Results).
/// </summary>
public sealed class ResultStore : IResultStore
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes a store over a context.
    /// </summary>
    /// <param name="context">The database session to read through.</param>
    public ResultStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<ResultRunResponse>?> ReadRunsAsync
    (
        Guid searchId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        var isSeen = await _context
            .SearchMatrices
            .AsNoTracking()
            .Where(visibility.Searches())
            .AnyAsync(search => search.Id == searchId, cancellationToken)
            .ConfigureAwait(false);

        if (!isSeen)
        {
            return null;
        }

        // Serves: the runs one search took part in, through ix_matrix_run_search_matrix_id; each
        // run is found by its key.
        return await _context
            .MatrixRuns
            .AsNoTracking()
            .Where(part => part.SearchMatrixId == searchId)
            .Join
            (
                _context.Runs,
                part => part.RunId,
                run => run.Id,
                (part, run) => new ResultRunResponse(part.Id, run.StartedUtc, part.Outcome)
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }



    /// <inheritdoc />
    public async Task<SearchRunKey?> FindSearchRunAsync
    (
        Guid searchRunId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        var found = await _context
            .MatrixRuns
            .AsNoTracking()
            .Where(part => part.Id == searchRunId)
            .Join
            (
                _context.SearchMatrices.Where(visibility.Searches()),
                part => part.SearchMatrixId,
                search => search.Id,
                (part, _) => new { part.RunId, part.SearchMatrixId }
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return found.Count == 0
            ? null
            : new SearchRunKey(found[0].RunId, found[0].SearchMatrixId);
    }
}
