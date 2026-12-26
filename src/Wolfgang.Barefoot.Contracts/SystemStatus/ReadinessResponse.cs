namespace Wolfgang.Barefoot.Contracts.SystemStatus;

/// <summary>
/// The answer of <c>GET /readiness</c>: the state, and while it is not
/// <see cref="ReadinessStatus.Ready"/> the error code and message a data endpoint answers with.
/// </summary>
/// <param name="State">Where the API stands with its database.</param>
/// <param name="Code">The <c>503</c> code of the state; <see langword="null"/> when ready.</param>
/// <param name="Message">What the caller is told; <see langword="null"/> when ready.</param>
/// <param name="Attempts">How many probes have started since the API did.</param>
/// <param name="ElapsedSeconds">How long the last probe that ended took; zero while a probe is in flight.</param>
/// <param name="ResetsAtUtc">When the free allowance comes back; set only when it is used up.</param>
/// <param name="PendingMigrations">The migrations the database lacks; empty unless one is missing.</param>
public sealed record ReadinessResponse
(
    ReadinessStatus State,
    string? Code,
    string? Message,
    int Attempts,
    double ElapsedSeconds,
    DateTimeOffset? ResetsAtUtc,
    IReadOnlyList<string> PendingMigrations
);
