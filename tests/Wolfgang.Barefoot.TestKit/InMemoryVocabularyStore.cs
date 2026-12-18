using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// Room vocabularies and run starts held in memory, for tests of the service that tells which
/// values have gone stale.
/// </summary>
public sealed class InMemoryVocabularyStore : IVocabularyStore
{
    private readonly List<SeenVocabularyValue> _values = [];

    private readonly List<DateTimeOffset> _runStarts = [];



    /// <summary>
    /// Adds a value.
    /// </summary>
    /// <param name="value">The value and when it was last seen.</param>
    public void Hold(SeenVocabularyValue value)
    {
        ArgumentNullException.ThrowIfNull(value);

        _values.Add(value);
    }



    /// <summary>
    /// Adds a run that read results.
    /// </summary>
    /// <param name="startedUtc">When the run started.</param>
    public void HoldRun(DateTimeOffset startedUtc)
    {
        _runStarts.Add(startedUtc);
    }



    /// <inheritdoc />
    public Task<IReadOnlyList<SeenVocabularyValue>> ReadValuesAsync(VocabularyKind? kind, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<SeenVocabularyValue> values = _values
            .Where(value => kind is null || value.Kind == kind)
            .OrderBy(value => value.Kind)
            .ThenBy(value => value.Value, StringComparer.Ordinal)
            .ToList();

        return Task.FromResult(values);
    }



    /// <inheritdoc />
    public Task<Page<SeenVocabularyValue>> ListValuesAsync
    (
        VocabularyKind? kind,
        string? find,
        PageQuery query,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        var matching = _values
            .Where
            (
                value => (kind is null || value.Kind == kind)
                    && (string.IsNullOrWhiteSpace(find) || value.Value.Contains(find.Trim(), StringComparison.OrdinalIgnoreCase))
            )
            .ToList();
        var cursor = query.Cursor;
        var ascending = query.Sort.IsDescending == (cursor?.IsBefore == true);
        var sign = ascending ? 1 : -1;

        var beyond = cursor is null
            ? matching
            : matching.Where
            (
                value => Math.Sign(string.CompareOrdinal(value.Value, cursor.SortValue)) == sign
                    || (string.Equals(value.Value, cursor.SortValue, StringComparison.Ordinal) && Math.Sign(value.Id.CompareTo(cursor.RowId)) == sign)
            );

        var ordered = ascending
            ? beyond
                .OrderBy(value => value.Value, StringComparer.Ordinal)
                .ThenBy(value => value.Id)
            : beyond
                .OrderByDescending(value => value.Value, StringComparer.Ordinal)
                .ThenByDescending(value => value.Id);

        return Task.FromResult
        (
            PageSlice.Of
            (
                query,
                ordered
                    .Take(query.Size + 1)
                    .ToList(),
                matching.Count,
                value => (value.Value, value.Id)
            )
        );
    }



    /// <inheritdoc />
    public Task<IReadOnlyList<DateTimeOffset>> ReadRunStartsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<DateTimeOffset> starts = _runStarts.ToList();

        return Task.FromResult(starts);
    }
}
