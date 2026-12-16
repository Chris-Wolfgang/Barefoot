using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Text;

/// <summary>
/// Rooms left and stops are read exactly, with the noun agreeing with the number (DESIGN §3;
/// Barefoot#84).
/// </summary>
public sealed class CountTextTests
{
    [Theory]
    [InlineData("1 ROOM LEFT", 1)]
    [InlineData("4 ROOMS LEFT", 4)]
    [InlineData("12 ROOMS LEFT", 12)]
    public void TryParseRoomsLeft_when_the_text_is_a_count_in_the_site_form_reads_it(string text, int expected)
    {
        Assert.True(CountText.TryParseRoomsLeft(text, out var count));
        Assert.Equal(expected, count);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0 ROOMS LEFT")]
    [InlineData("1 ROOMS LEFT")]
    [InlineData("4 ROOM LEFT")]
    [InlineData("04 ROOMS LEFT")]
    [InlineData("4 rooms left")]
    [InlineData("4  ROOMS LEFT")]
    [InlineData("ROOMS LEFT")]
    [InlineData("SOLD OUT for your dates")]
    [InlineData("4 ROOMS LEFT $14,044")]
    [InlineData("99999999999 ROOMS LEFT")]
    public void TryParseRoomsLeft_when_the_text_is_not_exactly_a_count_refuses_it(string? text)
    {
        Assert.False(CountText.TryParseRoomsLeft(text, out var count));
        Assert.Equal(0, count);
    }



    [Theory]
    [InlineData("0 Stops", 0)]
    [InlineData("1 Stop", 1)]
    [InlineData("2 Stops", 2)]
    [InlineData("10 Stops", 10)]
    public void TryParseStops_when_the_text_is_a_count_in_the_site_form_reads_it(string text, int expected)
    {
        Assert.True(CountText.TryParseStops(text, out var count));
        Assert.Equal(expected, count);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1 Stops")]
    [InlineData("2 Stop")]
    [InlineData("0 Stop")]
    [InlineData("01 Stop")]
    [InlineData("1 stop")]
    [InlineData("Nonstop")]
    [InlineData("1 Stop - Overnight")]
    public void TryParseStops_when_the_text_is_not_exactly_a_count_refuses_it(string? text)
    {
        Assert.False(CountText.TryParseStops(text, out var count));
        Assert.Equal(0, count);
    }
}
