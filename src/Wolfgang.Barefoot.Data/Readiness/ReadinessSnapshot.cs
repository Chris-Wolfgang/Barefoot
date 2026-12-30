using Wolfgang.Barefoot.Data.Schema;

namespace Wolfgang.Barefoot.Data.Readiness;

/// <summary>
/// Everything <see cref="DatabaseReadiness"/> knows at one instant, read in one go so that the state
/// and the values that go with it agree: <see cref="DatabaseReadiness.Snapshot"/> makes it.
/// </summary>
/// <param name="State">Where the host stands with its database.</param>
/// <param name="Attempts">How many probes have started.</param>
/// <param name="Elapsed">How long the last probe took, or has taken so far.</param>
/// <param name="ResetsAtUtc">When the free allowance comes back; set only in <see cref="ReadinessState.QuotaExhausted"/>.</param>
/// <param name="Schema">The schema the last answered probe read; <see langword="null"/> before one has.</param>
public sealed record ReadinessSnapshot
(
    ReadinessState State,
    int Attempts,
    TimeSpan Elapsed,
    DateTimeOffset? ResetsAtUtc,
    SchemaStatus? Schema
);
