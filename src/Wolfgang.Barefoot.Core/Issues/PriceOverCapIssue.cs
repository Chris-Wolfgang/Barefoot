using System.Globalization;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Contracts.Scraping;

namespace Wolfgang.Barefoot.Core.Issues;

/// <summary>
/// The Admin-only issue for a run whose scraper skipped a room card or round trip because its price
/// was above $99,999.99, more than any price the site shows (Barefoot#916). The rest of the lookup
/// is stored; the skipped card is not, so an Admin looks into it.
/// </summary>
public static class PriceOverCapIssue
{
    /// <summary>The longest subject an issue stores.</summary>
    public const int MaxSubjectLength = NegativeFareIssue.MaxSubjectLength;

    private const string Ellipsis = "…";



    /// <summary>
    /// The issue for a lookup of a run that skipped cards for their price.
    /// </summary>
    /// <param name="runId">The run; one issue per run, however many of its lookups skipped a card.</param>
    /// <param name="what">What the lookup was of, for example <c>room</c> or <c>flight</c>.</param>
    /// <param name="skipped">The skipped cards; the first one is named.</param>
    /// <param name="raisedUtc">When the lookup's result was stored.</param>
    /// <exception cref="ArgumentException"><paramref name="what"/> is blank, or <paramref name="skipped"/> is empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="skipped"/> is <see langword="null"/>.</exception>
    public static NewIssue Of
    (
        Guid runId,
        string what,
        IReadOnlyList<SkippedPrice> skipped,
        DateTimeOffset raisedUtc
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(what);
        ArgumentNullException.ThrowIfNull(skipped);

        if (skipped.Count == 0)
        {
            throw new ArgumentException("At least one skipped card is needed.", nameof(skipped));
        }

        var first = skipped[0];
        var subject = string.Create
        (
            CultureInfo.InvariantCulture,
            $"A {what} lookup skipped {skipped.Count} card(s) priced above $99,999.99: card {first.CardNumber}, room {first.RoomCategoryCode.Trim()}, {first.PriceText.Trim()}."
        );

        return new NewIssue
        {
            // Not used: the store raises the issue for each Admin.
            UserId = Guid.Empty,
            Kind = IssueKind.PriceOverCap,
            Subject = subject.Length <= MaxSubjectLength
                ? subject
                : string.Concat(subject.AsSpan(0, MaxSubjectLength - Ellipsis.Length), Ellipsis),
            ResolvesWhen = "Nothing clears it on its own: look into the run's lookup and the price the site showed.",
            TargetId = runId,
            RaisedUtc = raisedUtc,
        };
    }
}
