using System.Globalization;
using Wolfgang.Barefoot.Contracts.Runs;

namespace Wolfgang.Barefoot.Web.Components.Pages;

/// <summary>
/// What a row of the Runs page's history says (DESIGN §12, Runs): when the run started and what started
/// it, how it ended, how long it took, and how much of its work was done.
/// </summary>
internal static class RunHistoryText
{
    private const string Separator = " \u00b7 ";

    private const string Moment = "ddd d MMM yyyy, HH:mm";



    /// <summary>When the run started, in the viewer's time zone: "Tue 4 Nov 2026, 06:00".</summary>
    /// <param name="run">The run.</param>
    /// <param name="zone">The viewer's time zone.</param>
    public static string Started(RunHistoryResponse run, TimeZoneInfo zone)
    {
        return Local(run.StartedUtc, zone).ToString(Moment, CultureInfo.InvariantCulture);
    }



    /// <summary>
    /// What started the run, and when it was resumed if it was: "scheduled · resumed 09:14", with the
    /// date too when the resume was on another day.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="zone">The viewer's time zone.</param>
    public static string Origin(RunHistoryResponse run, TimeZoneInfo zone)
    {
        if (run.ResumedUtc is not { } resumedUtc)
        {
            return run.Trigger;
        }

        var started = Local(run.StartedUtc, zone);
        var resumed = Local(resumedUtc, zone);
        var format = started.Date == resumed.Date
            ? "HH:mm"
            : Moment;

        return run.Trigger + Separator + "resumed " + resumed.ToString(format, CultureInfo.InvariantCulture);
    }



    /// <summary>How the run ended, in words.</summary>
    /// <param name="status">The run's status.</param>
    public static string Outcome(RunStatus status)
    {
        return status == RunStatus.InProgress
            ? "In progress"
            : status.ToString();
    }



    /// <summary>The class that colours an outcome. The words say the same (ADR 0008 §13).</summary>
    /// <param name="status">The run's status.</param>
    public static string OutcomeClass(RunStatus status)
    {
        return status switch
        {
            RunStatus.Complete => "searches-ok",
            RunStatus.Incomplete => "searches-warning",
            RunStatus.Failed => "searches-bad",
            _ => "searches-neutral",
        };
    }



    /// <summary>How long the worker was at it, "41 min", or <see cref="SearchRowText.None"/> when it never finished.</summary>
    /// <param name="minutes">The run's duration in minutes.</param>
    public static string Duration(int? minutes)
    {
        return minutes is { } value
            ? value.ToString(CultureInfo.InvariantCulture) + " min"
            : SearchRowText.None;
    }



    /// <summary>
    /// How much of one kind of work was done: "212" when all of it was, "36 of 38" when not, and how many
    /// of those failed after it, "208 · 14 failed".
    /// </summary>
    /// <param name="work">The run's room lookups or flight sets.</param>
    public static string Work(WorkProgress work)
    {
        var done = Number(work.DoneCount);
        var text = work.DoneCount == work.TotalCount
            ? done
            : done + " of " + Number(work.TotalCount);

        return work.FailedCount > 0
            ? text + Separator + Number(work.FailedCount) + " failed"
            : text;
    }



    /// <summary>How the run's digests went: "9 sent · 2 failed", "11 sent", or "none".</summary>
    /// <param name="run">The run.</param>
    public static string Digests(RunHistoryResponse run)
    {
        var sent = Number(run.SentDigestCount) + " sent";

        if (run.FailedDigestCount > 0)
        {
            return sent + Separator + Number(run.FailedDigestCount) + " failed";
        }

        return run.SentDigestCount > 0
            ? sent
            : "none";
    }



    /// <summary>The run's pace, "11.6 s per lookup", or <see langword="null"/> when nothing was done.</summary>
    /// <param name="secondsPerLookup">The run's time divided by the work done.</param>
    public static string? Pace(decimal? secondsPerLookup)
    {
        return secondsPerLookup is { } seconds
            ? seconds.ToString("0.0", CultureInfo.InvariantCulture) + " s per lookup"
            : null;
    }



    private static DateTimeOffset Local(DateTimeOffset utc, TimeZoneInfo zone)
    {
        return TimeZoneInfo.ConvertTime(utc, zone);
    }



    private static string Number(int count)
    {
        return count.ToString("N0", CultureInfo.InvariantCulture);
    }
}
