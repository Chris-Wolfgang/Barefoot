using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Issues;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Issues;

/// <summary>
/// The Admin-only issue for a run whose scraper skipped cards priced above $99,999.99 names the
/// run, how many cards and the first of them (Barefoot#916).
/// </summary>
public sealed class PriceOverCapIssueTests
{
    private static readonly Guid Run = Guid.Parse("0a1b2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d");

    private static readonly DateTimeOffset Raised = new(2026, 11, 4, 6, 41, 0, TimeSpan.Zero);



    [Fact]
    public void Of_when_given_skipped_cards_names_the_run_the_count_and_the_first_card()
    {
        var issue = PriceOverCapIssue.Of
        (
            Run,
            "room",
            [new SkippedPrice(2, " OWB ", " $128,418.50 "), new SkippedPrice(5, "RP", "$100,000")],
            Raised
        );

        Assert.Equal(Guid.Empty, issue.UserId);
        Assert.Equal(IssueKind.PriceOverCap, issue.Kind);
        Assert.Equal
        (
            "A room lookup skipped 2 card(s) priced above $99,999.99: card 2, room OWB, $128,418.50.",
            issue.Subject
        );
        Assert.Equal("Nothing clears it on its own: look into the run's lookup and the price the site showed.", issue.ResolvesWhen);
        Assert.Equal(Run, issue.TargetId);
        Assert.Equal(Raised, issue.RaisedUtc);
    }



    [Fact]
    public void Of_when_the_subject_would_be_too_long_clips_it_with_an_ellipsis()
    {
        var issue = PriceOverCapIssue.Of(Run, "flight", [new SkippedPrice(1, "RP", "$1" + string.Concat(Enumerable.Repeat(",000", 80)))], Raised);

        Assert.Equal(PriceOverCapIssue.MaxSubjectLength, issue.Subject.Length);
        Assert.EndsWith("…", issue.Subject, StringComparison.Ordinal);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Of_when_what_is_blank_throws(string? what)
    {
        Assert.ThrowsAny<ArgumentException>(() => PriceOverCapIssue.Of(Run, what!, [new SkippedPrice(1, "RP", "$100,000")], Raised));
    }



    [Fact]
    public void Of_when_no_card_was_skipped_throws()
    {
        Assert.Throws<ArgumentNullException>("skipped", () => PriceOverCapIssue.Of(Run, "room", null!, Raised));
        Assert.Throws<ArgumentException>("skipped", () => PriceOverCapIssue.Of(Run, "room", [], Raised));
    }
}
