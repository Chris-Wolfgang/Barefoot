using Wolfgang.Barefoot.Core.Dashboard;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// What a person's Dashboard is built from, held in memory, for tests of the Dashboard service. It
/// answers with exactly what a test gave it, whoever asks, and records who asked.
/// </summary>
public sealed class InMemoryDashboardStore : IDashboardStore
{
    /// <summary>What <see cref="ReadStripAsync"/> answers.</summary>
    public DashboardStrip Strip { get; set; } = new(0, LastSearchedUtc: null, LastDigestUtc: null);



    /// <summary>What <see cref="ReadLatestDigestAsync"/> answers.</summary>
    public SentDigest? LatestDigest { get; set; }



    /// <summary>
    /// What <see cref="ReadRecentAsync"/> reads from: the searches on runs, in the order the store
    /// answers them, the latest run first.
    /// </summary>
    public IList<SearchRunFacts> Recent { get; } = [];



    /// <summary>The person the last read was for, or <see langword="null"/> before any read.</summary>
    public Guid? LastPersonId { get; private set; }



    /// <summary>The run count the last <see cref="ReadRecentAsync"/> was given.</summary>
    public int? LastRunCount { get; private set; }



    /// <inheritdoc />
    public Task<DashboardStrip> ReadStripAsync(Guid personId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        LastPersonId = personId;

        return Task.FromResult(Strip);
    }



    /// <inheritdoc />
    public Task<SentDigest?> ReadLatestDigestAsync(Guid personId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        LastPersonId = personId;

        return Task.FromResult(LatestDigest);
    }



    /// <inheritdoc />
    /// <remarks>The entries of the first <paramref name="runCount"/> runs in <see cref="Recent"/>.</remarks>
    public Task<IReadOnlyList<SearchRunFacts>> ReadRecentAsync
    (
        Guid personId,
        int runCount,
        CancellationToken cancellationToken
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegative(runCount);
        cancellationToken.ThrowIfCancellationRequested();
        LastPersonId = personId;
        LastRunCount = runCount;

        var runs = Recent
            .Select(facts => facts.RunId)
            .Distinct()
            .Take(runCount)
            .ToHashSet();
        IReadOnlyList<SearchRunFacts> recent = Recent
            .Where(facts => runs.Contains(facts.RunId))
            .ToList();

        return Task.FromResult(recent);
    }
}
