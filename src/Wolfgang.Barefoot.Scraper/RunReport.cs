using System.Globalization;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Hosting;

namespace Wolfgang.Barefoot.Scraper;

/// <summary>
/// What <c>bf-scraper run</c> did with one run, and the exit code it gives (ADR 0007).
/// </summary>
/// <param name="RunId">The run.</param>
/// <param name="Ending">How the work ended.</param>
/// <param name="Status">The status the API derived when the run was finished here, or <see langword="null"/>.</param>
/// <param name="Rooms">The room lookups reported.</param>
/// <param name="Flights">The flight sets reported.</param>
internal sealed record RunReport(Guid RunId, RunEnd Ending, RunStatus? Status, WorkTally Rooms, WorkTally Flights)
{
    /// <summary>
    /// The exit code: <see cref="ExitCode.BreakerTripped"/> for a tripped breaker;
    /// <see cref="ExitCode.Partial"/> for a run ended elsewhere; otherwise by the status the API
    /// derived: <see cref="ExitCode.Ok"/> for Complete, <see cref="ExitCode.Partial"/> for
    /// Incomplete and <see cref="ExitCode.Failed"/> for Failed.
    /// </summary>
    public ExitCode ExitCode => (Ending, Status) switch
    {
        (RunEnd.Tripped, _) => ExitCode.BreakerTripped,
        (_, RunStatus.Complete) => ExitCode.Ok,
        (_, RunStatus.Failed) => ExitCode.Failed,
        _ => ExitCode.Partial,
    };



    /// <summary>
    /// What the verb writes: the run and how it ended, then the counts of each kind of work.
    /// </summary>
    public string Text()
    {
        var ended = Status is { } status
            ? status.ToString()
            : Ending.ToString();

        return string.Create
        (
            CultureInfo.InvariantCulture,
            $"run {RunId}: {ended}{Environment.NewLine}room lookups: {Rooms.Reported} reported, {Rooms.Failed} failed{Environment.NewLine}flight sets: {Flights.Reported} reported, {Flights.Failed} failed"
        );
    }
}
