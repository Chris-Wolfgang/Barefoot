using Wolfgang.Barefoot.Business.Issues;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// Tells the owner of a search that a digest of it could not be delivered, and takes that back when
/// one is delivered (DESIGN §9; ADR 0006 §3; Barefoot#110). When every digest of a send fails it tells
/// the Admins too, and takes that back when any digest is delivered (Barefoot#116).
/// </summary>
public sealed class DeliveryIssues
{
    private readonly IRunNoticeStore _searches;

    private readonly IIssueStore _issues;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="searches">Names the owner of a search.</param>
    /// <param name="issues">The open issues.</param>
    public DeliveryIssues(IRunNoticeStore searches, IIssueStore issues)
    {
        ArgumentNullException.ThrowIfNull(searches);
        ArgumentNullException.ThrowIfNull(issues);

        _searches = searches;
        _issues = issues;
    }



    /// <summary>
    /// Raises the issue for the owner of a search, whichever address failed. An owner who already
    /// has it open gets no second one, and a search the store no longer knows gets none.
    /// </summary>
    /// <param name="searchId">The search whose digest was not delivered.</param>
    /// <param name="now">When it failed.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    public async Task FailedAsync
    (
        Guid searchId,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var facts = await _searches
            .ReadFactsAsync([searchId], [], cancellationToken)
            .ConfigureAwait(false);

        if (!facts.Searches.TryGetValue(searchId, out var search))
        {
            return;
        }

        await _issues
            .RaiseAsync(RunIssues.DeliveryFailed(search.OwnerId, searchId, search.Name, now), cancellationToken)
            .ConfigureAwait(false);
    }



    /// <summary>
    /// Puts the issue of a search right: a digest of it was delivered.
    /// </summary>
    /// <param name="searchId">The search.</param>
    /// <param name="now">When the digest was delivered.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    public Task DeliveredAsync
    (
        Guid searchId,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        return _issues.ResolveAsync
        (
            IssueKind.DeliveryFailed,
            searchId,
            now,
            cancellationToken
        );
    }



    /// <summary>
    /// Raises the Admin-only issue that every digest of a send failed, for each Admin who does not
    /// have it open.
    /// </summary>
    /// <param name="failedCount">How many digests failed.</param>
    /// <param name="now">When they failed.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    public Task AllFailedAsync
    (
        int failedCount,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        return _issues.RaiseForAdminsAsync(RunIssues.AllDeliveriesFailed(failedCount, now), cancellationToken);
    }



    /// <summary>
    /// Puts the Admin-only issue right: a digest was delivered, so mail works again.
    /// </summary>
    /// <param name="now">When the digest was delivered.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    public Task AnyDeliveredAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        return _issues.ResolveAsync
        (
            IssueKind.AllDeliveriesFailed,
            targetId: null,
            now,
            cancellationToken
        );
    }
}
