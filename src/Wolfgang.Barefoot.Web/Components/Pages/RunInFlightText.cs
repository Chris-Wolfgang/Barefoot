using System.Globalization;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Web.Components.Pages;

/// <summary>
/// The words the card of the run in flight shows (DESIGN §12, Runs): when the run started and how long
/// it has gone on, when the scraper last claimed work, how much of each kind of work is done, and each
/// search's stage and run order. Every figure is formatted the same whatever the culture of the host.
/// </summary>
internal static class RunInFlightText
{
    /// <summary>What stands between two facts on one line.</summary>
    public const string Separator = SearchRowText.Separator;

    /// <summary>How often the page asks again while a run is in progress (DESIGN §12).</summary>
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(30);

    /// <summary>The words of each run priority, from Low to High.</summary>
    private static readonly string[] PriorityWords = ["Low", "Below normal", "Normal", "Above normal", "High"];



    /// <summary>When the run started, in UTC.</summary>
    /// <param name="startedUtc">When the run was created.</param>
    public static string Started(DateTimeOffset startedUtc)
    {
        return startedUtc
            .ToUniversalTime()
            .ToString("d MMM yyyy, HH:mm 'UTC'", CultureInfo.InvariantCulture);
    }



    /// <summary>How long the run has gone on, e.g. "26 min so far".</summary>
    /// <param name="startedUtc">When the run was created.</param>
    /// <param name="now">The time the page was loaded.</param>
    public static string SoFar(DateTimeOffset startedUtc, DateTimeOffset now)
    {
        return Span(now - startedUtc) + " so far";
    }



    /// <summary>
    /// Which worker last claimed work and how long ago, e.g. "NUC · last claim 8 s ago", or that
    /// nothing has been claimed yet.
    /// </summary>
    /// <param name="run">The run in flight.</param>
    /// <param name="now">The time the page was loaded.</param>
    public static string LastSeen(RunProgressResponse run, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(run);

        if (run.LastClaimUtc is not { } lastClaimUtc)
        {
            return "Nothing claimed yet";
        }

        var ago = "last claim " + Span(now - lastClaimUtc) + " ago";

        return run.WorkerName is { Length: > 0 } worker
            ? worker + Separator + ago
            : ago;
    }



    /// <summary>How many are done of how many, e.g. "132 of 212".</summary>
    /// <param name="work">One kind of the run's work.</param>
    public static string Done(WorkProgress work)
    {
        ArgumentNullException.ThrowIfNull(work);

        return Number(work.DoneCount) + " of " + Number(work.TotalCount);
    }



    /// <summary>
    /// What a line of work adds after its count: how many failed, or, for flight sets that have not
    /// started, that they wait for the room lookups. <see langword="null"/> when there is nothing to add.
    /// </summary>
    /// <param name="work">The kind of work the line is about.</param>
    /// <param name="waitsFor">
    /// The work this kind starts after, or <see langword="null"/> when it waits for none.
    /// </param>
    public static string? Note(WorkProgress work, WorkProgress? waitsFor)
    {
        ArgumentNullException.ThrowIfNull(work);

        if (work.FailedCount > 0)
        {
            return Number(work.FailedCount) + " failed";
        }

        return work.DoneCount == 0 && waitsFor is not null && waitsFor.DoneCount < waitsFor.TotalCount
            ? "start when room lookups finish"
            : null;
    }



    /// <summary>The share done, 0 to 100, for the bar under a count. No work at all is 0.</summary>
    /// <param name="work">One kind of the run's work.</param>
    public static int Percent(WorkProgress work)
    {
        ArgumentNullException.ThrowIfNull(work);

        return work.TotalCount <= 0
            ? 0
            : Math.Clamp(work.DoneCount * 100 / work.TotalCount, 0, 100);
    }



    /// <summary>The name of a search's stage, as DESIGN §8 calls it.</summary>
    /// <param name="stage">How far the search has come.</param>
    public static string Stage(SearchRunStage stage)
    {
        return stage switch
        {
            SearchRunStage.Exploded => "Exploded",
            SearchRunStage.Downloaded => "Downloaded",
            SearchRunStage.Aggregated => "Aggregated",
            SearchRunStage.Emailed => "Emailed",
            _ => "Not started",
        };
    }



    /// <summary>
    /// The class that colours a stage: a search still waiting for lookups is neutral, one past it is
    /// done with them. The words say the same (ADR 0008 §13).
    /// </summary>
    /// <param name="stage">How far the search has come.</param>
    public static string StageClass(SearchRunStage stage)
    {
        return stage >= SearchRunStage.Downloaded
            ? "searches-ok"
            : "searches-neutral";
    }



    /// <summary>A stored run order as the editor names it: Low, Below normal, Normal, Above normal or High.</summary>
    /// <param name="runOrder">The search's run order, 1 to 99.</param>
    public static string RunOrder(int runOrder)
    {
        return PriorityWords[(int)RunPriorities.PriorityOf(runOrder)];
    }



    /// <summary>A span as a person reads it: "8 s" under a minute, "26 min" under an hour, else "1 h 5 min".</summary>
    private static string Span(TimeSpan span)
    {
        // Stryker disable once Equality : a span of zero is set to zero, so "<=" changes nothing.
        if (span < TimeSpan.Zero)
        {
            span = TimeSpan.Zero;
        }

        if (span < TimeSpan.FromMinutes(1))
        {
            return Number((int)span.TotalSeconds) + " s";
        }

        if (span < TimeSpan.FromHours(1))
        {
            return Number((int)span.TotalMinutes) + " min";
        }

        return Number((int)span.TotalHours) + " h " + Number(span.Minutes) + " min";
    }



    private static string Number(int value)
    {
        return value.ToString("N0", CultureInfo.InvariantCulture);
    }
}
