using System.Runtime.InteropServices;

namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// What the row of a room lookup or a flight set says about its attempt (<see cref="ResultAcceptance"/>).
/// </summary>
/// <param name="Attempt">
/// The token of the claim that last handed the work out, or <see langword="null"/> before the first claim.
/// </param>
/// <param name="LeaseExpiresUtc">When the lease runs out, or <see langword="null"/> when nobody holds one.</param>
/// <param name="ResultSha256">The hash of the stored result, or <see langword="null"/> while there is none.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct AttemptState(Guid? Attempt, DateTimeOffset? LeaseExpiresUtc, string? ResultSha256);
