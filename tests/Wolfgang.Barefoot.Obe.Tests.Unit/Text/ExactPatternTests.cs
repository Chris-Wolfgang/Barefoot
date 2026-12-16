using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Text;

/// <summary>
/// Every pattern that reads page text is anchored, runs without backtracking and is time-limited
/// (DESIGN §3).
/// </summary>
public sealed class ExactPatternTests
{
    [Fact]
    public void TryMatch_when_the_whole_text_matches_gives_the_groups()
    {
        var pattern = new ExactPattern(@"\A(?<code>[A-Z]{3})\z");

        Assert.True(pattern.TryMatch("MBJ", out var match));
        Assert.Equal("MBJ", match.Groups["code"].Value);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("MBJ ")]
    [InlineData("xMBJ")]
    public void TryMatch_when_the_text_does_not_match_gives_nothing(string? text)
    {
        var pattern = new ExactPattern(@"\A(?<code>[A-Z]{3})\z");

        Assert.False(pattern.TryMatch(text, out var match));
        Assert.Null(match);
    }



    [Fact]
    public void TryMatch_when_the_match_runs_out_of_time_gives_nothing()
    {
        var pattern = new ExactPattern(@"\A(?:a|aa)*b\z", TimeSpan.FromTicks(1));

        Assert.False(pattern.TryMatch(new string('a', 2_000_000), out var match));
        Assert.Null(match);
    }



    [Theory]
    [InlineData("[A-Z]{3}")]
    [InlineData(@"\A[A-Z]{3}")]
    [InlineData(@"[A-Z]{3}\z")]
    [InlineData(@"^[A-Z]{3}$")]
    public void Constructor_when_the_pattern_is_not_anchored_at_both_ends_throws(string pattern)
    {
        Assert.Throws<ArgumentException>("pattern", () => new ExactPattern(pattern));
    }



    [Fact]
    public void Constructor_when_the_pattern_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("pattern", () => new ExactPattern(null!));
    }



    [Fact]
    public void Timeout_when_read_is_short_and_positive()
    {
        Assert.InRange(ExactPattern.Timeout, TimeSpan.FromMilliseconds(1), TimeSpan.FromSeconds(1));
    }



    [Fact]
    public void Constructor_when_the_pattern_is_not_anchored_says_how_it_must_be()
    {
        var refused = Assert.Throws<ArgumentException>(() => new ExactPattern("[A-Z]{3}"));

        Assert.StartsWith(@"An exact pattern starts with \A and ends with \z.", refused.Message, StringComparison.Ordinal);
    }



    [Fact]
    public void Constructor_when_the_pattern_needs_backtracking_throws()
    {
        Assert.Throws<NotSupportedException>(() => new ExactPattern(@"\A(?<a>x)\k<a>\z"));
    }



    [Fact]
    public void TryMatch_when_the_pattern_has_an_unnamed_group_captures_only_the_named_ones()
    {
        var pattern = new ExactPattern(@"\A(a)(?<b>b)\z");

        Assert.True(pattern.TryMatch("ab", out var match));
        Assert.Equal(["0", "b"], match.Groups.Keys);
    }
}
