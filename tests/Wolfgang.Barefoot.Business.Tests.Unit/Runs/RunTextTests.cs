using Wolfgang.Barefoot.Business.Runs;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// The free text of a run is stored trimmed and no longer than its column.
/// </summary>
public sealed class RunTextTests
{
    [Fact]
    public void MaxLengths_when_read_are_the_lengths_of_the_columns()
    {
        Assert.Equal(500, RunText.MaxAbortReasonLength);
        Assert.Equal(200, RunText.MaxNameLength);
    }



    [Theory]
    [InlineData("run", "run")]
    [InlineData("  run \t", "run")]
    [InlineData("12345", "12345")]
    [InlineData("123456", "12345")]
    [InlineData("  123456  ", "12345")]
    [InlineData("   ", "")]
    public void Within_when_given_a_text_trims_it_and_cuts_it_at_the_length(string text, string expected)
    {
        Assert.Equal(expected, RunText.Within(text, 5));
    }



    [Fact]
    public void Within_when_the_length_is_zero_is_empty()
    {
        Assert.Equal(string.Empty, RunText.Within("schedule", 0));
    }



    [Fact]
    public void Within_when_the_text_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("text", () => RunText.Within(null!, 5));
    }



    [Fact]
    public void Within_when_the_length_is_negative_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>("length", () => RunText.Within("schedule", -1));
    }
}
