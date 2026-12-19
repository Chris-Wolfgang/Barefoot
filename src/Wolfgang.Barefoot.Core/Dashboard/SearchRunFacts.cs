using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Core.Dashboard;

/// <summary>
/// One search on one run, as stored: what a row of the Dashboard's Recent results is built from
/// (<see cref="IDashboardStore.ReadRecentAsync"/>).
/// </summary>
public sealed record SearchRunFacts
{
    /// <summary>The search.</summary>
    public required Guid SearchId { get; init; }



    /// <summary>The search's name as it is now.</summary>
    public required string SearchName { get; init; }



    /// <summary>How many nights the search's stay is.</summary>
    public required int NightCount { get; init; }



    /// <summary>How many adults travel.</summary>
    public required int AdultCount { get; init; }



    /// <summary>How many children travel.</summary>
    public int ChildCount { get; init; }



    /// <summary>How many infants travel.</summary>
    public int InfantCount { get; init; }



    /// <summary>Whether the search looks up flights.</summary>
    public bool IncludeFlights { get; init; }



    /// <summary>The run.</summary>
    public required Guid RunId { get; init; }



    /// <summary>The id of the search's part of the run.</summary>
    public required Guid SearchRunId { get; init; }



    /// <summary>When the run started.</summary>
    public required DateTimeOffset RunStartedUtc { get; init; }



    /// <summary>How the run went for the search; it is in progress until the run is finished.</summary>
    public RunStatus Outcome { get; init; }



    /// <summary>
    /// Why the run stopped, or <see langword="null"/> when it did not stop or gave no reason.
    /// </summary>
    public string? AbortReason { get; init; }



    /// <summary>
    /// What kind of trouble made the run stop, or <see langword="null"/> when it did not stop or the
    /// worker could not tell.
    /// </summary>
    public AbortKind? AbortKind { get; init; }



    /// <summary>Why the run left the search out, or <see langword="null"/> when it looked the search up.</summary>
    public string? SkipReason { get; init; }



    /// <summary>How many lookups the search wanted.</summary>
    public int LookupCount { get; init; }



    /// <summary>How many of them have a result or an error.</summary>
    public int DoneLookupCount { get; init; }



    /// <summary>How many of them failed.</summary>
    public int FailedLookupCount { get; init; }



    /// <summary>
    /// When the last of the search's lookups was captured, or <see langword="null"/> when none was.
    /// </summary>
    public DateTimeOffset? LastCapturedUtc { get; init; }



    /// <summary>
    /// When the search's digest for the run was sent to the person, or <see langword="null"/> when it
    /// was not.
    /// </summary>
    public DateTimeOffset? DigestSentUtc { get; init; }



    /// <summary>
    /// The totals stored for the search's part of the run when the search was completed, or
    /// <see langword="null"/> when none were or the search has been changed since: its filters may
    /// no longer be the ones the totals were worked out with (Barefoot#828).
    /// </summary>
    public PartTotals? Totals { get; init; }
}
