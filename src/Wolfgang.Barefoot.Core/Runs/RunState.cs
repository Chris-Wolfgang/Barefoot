using Wolfgang.Barefoot.Contracts.Runs;

namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// Where a run stands, as starting and resuming need to know it (ADR 0019).
/// </summary>
/// <param name="Id">The run.</param>
/// <param name="Status">Where it stands.</param>
/// <param name="LatestLeaseExpiresUtc">
/// When the last of the leases on its room lookups and flight sets runs out, or
/// <see langword="null"/> when nobody holds one.
/// </param>
/// <param name="LastClaimUtc">
/// When a worker last claimed a room lookup or a flight set of the run, or <see langword="null"/>
/// when none was ever claimed (ADR 0020).
/// </param>
public sealed record RunState
(
    Guid Id,
    RunStatus Status,
    DateTimeOffset? LatestLeaseExpiresUtc,
    DateTimeOffset? LastClaimUtc = null
);
