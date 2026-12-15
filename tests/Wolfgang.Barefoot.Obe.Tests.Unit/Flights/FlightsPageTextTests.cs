using Wolfgang.Barefoot.Obe.Flights;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Flights;

/// <summary>
/// The Flights step's heading and count are read exactly, so a lookup can check the page is the
/// one it asked for (DESIGN §3; Barefoot#85).
/// </summary>
public sealed class FlightsPageTextTests
{
    [Theory]
    [InlineData("PHILADELPHIA (PHL) - ST LUCIA HEWANORRA (UVF)", "PHL", "UVF")]
    [InlineData("NEWARK (EWR) - MONTEGO BAY (MBJ)", "EWR", "MBJ")]
    [InlineData("SPRINGFIELD, STATE(ST) (SGF) - NASSAU (NAS)", "SGF", "NAS")]
    [InlineData("WILKES-BARRE - SCRANTON (AVP) - NASSAU (NAS)", "AVP", "NAS")]
    public void TryParseHeading_when_the_text_is_two_airports_reads_both_codes(string text, string departure, string gateway)
    {
        Assert.True(FlightsPageText.TryParseHeading(text, out var readDeparture, out var readGateway));
        Assert.Equal(departure, readDeparture);
        Assert.Equal(gateway, readGateway);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("PHILADELPHIA (PHL)")]
    [InlineData("PHILADELPHIA (PHL) ST LUCIA HEWANORRA (UVF)")]
    [InlineData("PHILADELPHIA (PHL)-ST LUCIA HEWANORRA (UVF)")]
    [InlineData("PHILADELPHIA (PH) - ST LUCIA HEWANORRA (UVF)")]
    [InlineData("PHILADELPHIA (PHL) - ST LUCIA HEWANORRA")]
    [InlineData(" (PHL) - ST LUCIA HEWANORRA (UVF)")]
    [InlineData("A (PHL) - B (MIA) - C (UVF)")]
    public void TryParseHeading_when_the_text_is_not_exactly_two_airports_refuses_it(string? text)
    {
        Assert.False(FlightsPageText.TryParseHeading(text, out var departure, out var gateway));
        Assert.Empty(departure);
        Assert.Empty(gateway);
    }



    [Theory]
    [InlineData("50 ROUNDTRIPS MATCHING YOUR PREFERENCES", 50)]
    [InlineData("1 ROUNDTRIP MATCHING YOUR PREFERENCES", 1)]
    [InlineData("0 ROUNDTRIPS MATCHING YOUR PREFERENCES", 0)]
    public void TryParseCount_when_the_text_is_a_count_reads_it(string text, int expected)
    {
        Assert.True(FlightsPageText.TryParseCount(text, out var count));
        Assert.Equal(expected, count);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1 ROUNDTRIPS MATCHING YOUR PREFERENCES")]
    [InlineData("50 ROUNDTRIP MATCHING YOUR PREFERENCES")]
    [InlineData("050 ROUNDTRIPS MATCHING YOUR PREFERENCES")]
    [InlineData("50 roundtrips matching your preferences")]
    [InlineData("50 ROUNDTRIPS")]
    [InlineData("99999999999 ROUNDTRIPS MATCHING YOUR PREFERENCES")]
    public void TryParseCount_when_the_text_is_not_exactly_a_count_refuses_it(string? text)
    {
        Assert.False(FlightsPageText.TryParseCount(text, out var count));
        Assert.Equal(0, count);
    }
}
