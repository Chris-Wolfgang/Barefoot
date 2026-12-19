using System.Runtime.InteropServices;
using Wolfgang.Barefoot.Contracts.Runs;

namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// What <see cref="RunStart"/> needs to know of the run that was started last.
/// </summary>
/// <param name="Status">Where that run stands.</param>
/// <param name="LatestLeaseExpiresUtc">
/// When the last of the leases on its lookups and flight sets runs out, or <see langword="null"/>
/// when nobody holds one.
/// </param>
/// <param name="LastClaimUtc">
/// When a worker last claimed a room lookup or a flight set of that run, or <see langword="null"/>
/// when none was ever claimed (ADR 0020).
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct LastRun
(
    RunStatus Status,
    DateTimeOffset? LatestLeaseExpiresUtc,
    DateTimeOffset? LastClaimUtc = null
);
