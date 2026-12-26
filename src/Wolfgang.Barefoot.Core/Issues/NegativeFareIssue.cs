using System.Globalization;
using Wolfgang.Barefoot.Contracts.Issues;

namespace Wolfgang.Barefoot.Core.Issues;

/// <summary>
/// The Admin-only issue for a run that stored an airfare below zero: the site's total for the room
/// with flights was less than the price of the room alone (Barefoot#897). The airfare is stored as
/// it is, but that should never happen, so an Admin looks into it.
/// </summary>
public static class NegativeFareIssue
{
    /// <summary>The longest subject an issue stores.</summary>
    public const int MaxSubjectLength = 200;

    private const string Ellipsis = "…";



    /// <summary>
    /// The issue for a flight-set lookup of a run that stored airfares below zero.
    /// </summary>
    /// <param name="runId">The run; one issue per run, however many of its lookups stored one.</param>
    /// <param name="roomCategoryCode">The category code of the room of the lowest airfare.</param>
    /// <param name="totalAmount">The site's total for that room with flights.</param>
    /// <param name="roomAmount">The price of that room alone.</param>
    /// <param name="count">How many airfares below zero the lookup stored.</param>
    /// <param name="raisedUtc">When the lookup's result was stored.</param>
    public static NewIssue Of
    (
        Guid runId,
        string roomCategoryCode,
        decimal totalAmount,
        decimal roomAmount,
        int count,
        DateTimeOffset raisedUtc
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roomCategoryCode);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

        var subject = string.Create
        (
            CultureInfo.InvariantCulture,
            $"A run stored {count} airfare(s) below zero: the total with flights, {totalAmount:0.00}, was less than the {roomCategoryCode.Trim()} room alone, {roomAmount:0.00}."
        );

        return new NewIssue
        {
            // Not used: the store raises the issue for each Admin.
            UserId = Guid.Empty,
            Kind = IssueKind.NegativeFareStored,
            Subject = subject.Length <= MaxSubjectLength
                ? subject
                : string.Concat(subject.AsSpan(0, MaxSubjectLength - Ellipsis.Length), Ellipsis),
            ResolvesWhen = "Nothing clears it on its own: look into the run's room and flight lookups.",
            TargetId = runId,
            RaisedUtc = raisedUtc,
        };
    }
}
