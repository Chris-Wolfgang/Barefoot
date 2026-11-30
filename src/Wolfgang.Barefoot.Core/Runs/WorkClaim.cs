namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// A worker's claim of the next piece of work in a run (<see cref="IRunStore"/>; ADR 0003).
/// </summary>
/// <param name="RunId">The run.</param>
/// <param name="Worker">The worker, as it named itself.</param>
/// <param name="NowUtc">The present instant. A lease that ends at or before it is no longer held.</param>
/// <param name="LeaseExpiresUtc">When the lease that this claim takes runs out.</param>
public sealed record WorkClaim
(
    Guid RunId,
    string Worker,
    DateTimeOffset NowUtc,
    DateTimeOffset LeaseExpiresUtc
);
