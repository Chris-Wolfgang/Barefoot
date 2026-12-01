using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;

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
    public Task<IReadOnlyList<DateTimeOffset>> ReadRunStartsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<DateTimeOffset> starts = _runStarts.ToList();

        return Task.FromResult(starts);
    }
}
