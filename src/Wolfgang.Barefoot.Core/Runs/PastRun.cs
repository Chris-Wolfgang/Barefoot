using Wolfgang.Barefoot.Contracts.Runs;

namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// A run that is over, as the store keeps it (<see cref="IRunMonitorStore"/>): what its row of the
/// history is worked out from.
/// </summary>
/// <param name="Id">The run's id.</param>
/// <param name="Trigger">What started the run, as the caller named it.</param>
/// <param name="Status">How the run ended.</param>
/// <param name="StartedUtc">When the run was created.</param>
/// <param name="ResumedUtc">When the run was last resumed, or <see langword="null"/> when it never was.</param>
/// <param name="FinishedUtc">When the run was finished, or <see langword="null"/> when it never was.</param>
/// <param name="WorkedSecondsBeforeResume">How many seconds the run had worked before it was last resumed.</param>
/// <param name="AbortReason">Why the worker stopped early, or <see langword="null"/> when it did not.</param>
/// <param name="Lookups">The run's room lookups.</param>
/// <param name="FlightSets">The run's flight sets.</param>
/// <param name="SentDigestCount">How many of the run's digests were sent.</param>
/// <param name="FailedDigestCount">How many could not be delivered.</param>
public sealed record PastRun
(
    Guid Id,
    string Trigger,
    RunStatus Status,
    DateTimeOffset StartedUtc,
    DateTimeOffset? ResumedUtc,
    DateTimeOffset? FinishedUtc,
    int WorkedSecondsBeforeResume,
    string? AbortReason,
    WorkProgress Lookups,
    WorkProgress FlightSets,
    int SentDigestCount,
    int FailedDigestCount
);
