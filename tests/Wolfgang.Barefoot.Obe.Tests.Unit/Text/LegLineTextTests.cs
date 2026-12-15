using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Text;

/// <summary>
/// Each line of a flight leg is read exactly or not at all (DESIGN §3; Barefoot#84). The samples
/// are the lines captured for docs/API-NOTES.md.
/// </summary>
public sealed class LegLineTextTests
{
    [Theory]
    [InlineData("American Airlines Flight # 1252", "American Airlines", 1252)]
    [InlineData("American Airlines Flight # 823", "American Airlines", 823)]
    [InlineData("JetBlue Airways Flight # 1263", "JetBlue Airways", 1263)]
    [InlineData("Delta Air Lines Flight # 1", "Delta Air Lines", 1)]
    public void TryParseFlight_when_the_text_is_a_flight_line_reads_the_carrier_and_the_number(string text, string carrier, int number)
    {
        Assert.True(LegLineText.TryParseFlight(text, out var readCarrier, out var readNumber));
        Assert.Equal(carrier, readCarrier);
        Assert.Equal(number, readNumber);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Flight # 1252")]
    [InlineData("American Airlines Flight #1252")]
    [InlineData("American Airlines Flight # 0")]
    [InlineData("American Airlines Flight # 01252")]
    [InlineData("American Airlines Flight # 123456")]
    [InlineData("American Airlines Flight # 1252 ")]
    [InlineData("American Airlines Flight # AA1252")]
    [InlineData("American Airlines Flight # 1252\nSunday, Aug 09, 2026")]
    public void TryParseFlight_when_the_text_is_not_exactly_a_flight_line_refuses_it(string? text)
    {
        Assert.False(LegLineText.TryParseFlight(text, out var carrier, out var number));
        Assert.Empty(carrier);
        Assert.Equal(0, number);
    }



    [Theory]
    [InlineData("Standard Economy (Q)", "Standard Economy", "Q")]
    [InlineData("First (F)", "First", "F")]
    public void TryParseCabin_when_the_text_is_a_cabin_line_reads_the_cabin_and_the_fare_code(string text, string cabin, string fareCode)
    {
        Assert.True(LegLineText.TryParseCabin(text, out var readCabin, out var readFare));
        Assert.Equal(cabin, readCabin);
        Assert.Equal(fareCode, readFare);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Standard Economy")]
    [InlineData("(Q)")]
    [InlineData("Standard Economy (q)")]
    [InlineData("Standard Economy (QX)")]
    [InlineData("Standard Economy(Q)")]
    [InlineData("Standard Economy (Q) ")]
    public void TryParseCabin_when_the_text_is_not_exactly_a_cabin_line_refuses_it(string? text)
    {
        Assert.False(LegLineText.TryParseCabin(text, out var cabin, out var fareCode));
        Assert.Empty(cabin);
        Assert.Empty(fareCode);
    }



    [Theory]
    [InlineData("06:00 AM Philadelphia Intl Arpt (PHL)", 6, 0, "Philadelphia Intl Arpt", "PHL")]
    [InlineData("12:06 AM Philadelphia Intl Arpt (PHL)", 0, 6, "Philadelphia Intl Arpt", "PHL")]
    [InlineData("10:25 PM Douglas International Arpt (CLT)", 22, 25, "Douglas International Arpt", "CLT")]
    [InlineData("01:30 PM Hewanorra Intl (UVF)", 13, 30, "Hewanorra Intl", "UVF")]
    public void TryParseTimeAndAirport_when_the_text_is_a_time_and_an_airport_reads_both(string text, int hour, int minute, string name, string code)
    {
        Assert.True(LegLineText.TryParseTimeAndAirport(text, out var time, out var readName, out var readCode));
        Assert.Equal(new TimeOnly(hour, minute), time);
        Assert.Equal(name, readName);
        Assert.Equal(code, readCode);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("06:00 AM")]
    [InlineData("Philadelphia Intl Arpt (PHL)")]
    [InlineData("13:00 PM Philadelphia Intl Arpt (PHL)")]
    [InlineData("06:00 AM Philadelphia Intl Arpt")]
    [InlineData("06:00 AM Springfield, STATE(ST)")]
    [InlineData("06:00 AM  Philadelphia Intl Arpt (PHL)")]
    [InlineData("Departing: 06:00 AM Philadelphia Intl Arpt (PHL)")]
    public void TryParseTimeAndAirport_when_either_part_is_not_exact_refuses_it(string? text)
    {
        Assert.False(LegLineText.TryParseTimeAndAirport(text, out var time, out var name, out var code));
        Assert.Equal(default, time);
        Assert.Empty(name);
        Assert.Empty(code);
    }



    [Theory]
    [InlineData("Flight operated by American Airlines |", "American Airlines")]
    [InlineData("Flight operated by Envoy Air As American Eagle |", "Envoy Air As American Eagle")]
    public void TryParseOperatedBy_when_the_text_names_the_operating_carrier_reads_it(string text, string carrier)
    {
        Assert.True(LegLineText.TryParseOperatedBy(text, out var readCarrier));
        Assert.Equal(carrier, readCarrier);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Flight operated by American Airlines")]
    [InlineData("Flight operated by  |")]
    [InlineData("Flight operated by |")]
    [InlineData("flight operated by American Airlines |")]
    [InlineData("Flight operated by American Airlines ||")]
    [InlineData("Flight operated by American Airlines | ")]
    public void TryParseOperatedBy_when_the_text_is_not_exactly_that_sentence_refuses_it(string? text)
    {
        Assert.False(LegLineText.TryParseOperatedBy(text, out var carrier));
        Assert.Empty(carrier);
    }
}
