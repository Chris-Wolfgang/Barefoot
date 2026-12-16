using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Obe.Flights;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Flights;

/// <summary>
/// A leg is built only when every one of its lines is read (DESIGN §3; Barefoot#84, Barefoot#85).
/// The texts are the legs captured for docs/API-NOTES.md.
/// </summary>
public sealed class LegReaderTests
{
    private static readonly LegTexts Codeshare = new
    (
        "American Airlines Flight # 1252\nSunday, Aug 09, 2026\nStandard Economy (Q)",
        "Departing:\n06:00 AM Philadelphia Intl Arpt (PHL)",
        "Arriving:\n08:52 AM Miami Intl (MIA)\nFlight operated by Envoy Air |"
    );



    [Fact]
    public void TryRead_when_every_part_reads_builds_the_leg()
    {
        Assert.True(LegReader.TryRead(Codeshare, out var leg, out var error));
        Assert.Null(error);
        Assert.Equal
        (
            new ScrapedLeg
            (
                "American Airlines",
                "1252",
                "Envoy Air",
                "Standard Economy",
                "Q",
                new DateOnly(2026, 8, 9),
                new TimeOnly(6, 0),
                "PHL",
                new TimeOnly(8, 52),
                "MIA",
                false
            ),
            leg
        );
    }



    [Fact]
    public void TryRead_when_the_arrival_names_no_operator_takes_the_marketing_carrier()
    {
        var texts = new LegTexts
        (
            "American Airlines Flight # 1827\nSunday, Aug 16, 2026 - Overnight Flight\nStandard Economy (Q)",
            "Departing:\n10:25 PM Douglas International Arpt (CLT)",
            "Arriving:\n12:06 AM Philadelphia Intl Arpt (PHL)"
        );

        Assert.True(LegReader.TryRead(texts, out var leg, out _));
        Assert.Equal("American Airlines", leg.OperatingCarrier);
        Assert.True(leg.IsOvernight);
        Assert.Equal(new TimeOnly(0, 6), leg.ArrivalTime);
    }



    [Fact]
    public void TryRead_when_the_browser_ends_lines_with_carriage_returns_reads_the_leg()
    {
        var texts = new LegTexts
        (
            Codeshare.FlightNumberText.Replace("\n", "\r\n", StringComparison.Ordinal),
            Codeshare.DepartingText.Replace("\n", "\r\n", StringComparison.Ordinal),
            Codeshare.ArrivingText.Replace("\n", "\r\n", StringComparison.Ordinal)
        );

        Assert.True(LegReader.TryRead(texts, out var leg, out _));
        Assert.Equal("MIA", leg.ArrivalAirportCode);
    }



    [Theory]
    [InlineData("American Airlines Flight # 1252\nSunday, Aug 09, 2026", "The flight part has 2 lines, not 3.")]
    [InlineData("American Airlines Flight # 1252\nSunday, Aug 09, 2026\nStandard Economy (Q)\nx", "The flight part has 4 lines, not 3.")]
    [InlineData("American Airlines 1252\nSunday, Aug 09, 2026\nStandard Economy (Q)", "The flight line is not a carrier and a flight number.")]
    [InlineData("American Airlines Flight # 1252\nSaturday, Aug 09, 2026\nStandard Economy (Q)", "The date line is not a date.")]
    [InlineData("American Airlines Flight # 1252\nSunday, Aug 09, 2026\nStandard Economy", "The cabin line is not a cabin and a fare code.")]
    public void TryRead_when_the_flight_part_does_not_read_says_what_and_builds_nothing(string flightNumberText, string expected)
    {
        var texts = Codeshare with { FlightNumberText = flightNumberText };

        Assert.False(LegReader.TryRead(texts, out var leg, out var error));
        Assert.Null(leg);
        Assert.Equal(expected, error);
    }



    [Theory]
    [InlineData("Departing:", "The 'Departing:' part has 1 lines, not 2.")]
    [InlineData("Departing:\n06:00 AM Philadelphia Intl Arpt (PHL)\nFlight operated by Envoy Air |", "The 'Departing:' part has 3 lines, not 2.")]
    [InlineData("Leaving:\n06:00 AM Philadelphia Intl Arpt (PHL)", "The 'Departing:' part does not start with 'Departing:'.")]
    [InlineData("Departing:\n06:00 AM Philadelphia Intl Arpt", "The 'Departing:' line is not a time and an airport.")]
    public void TryRead_when_the_departure_does_not_read_says_what_and_builds_nothing(string departingText, string expected)
    {
        var texts = Codeshare with { DepartingText = departingText };

        Assert.False(LegReader.TryRead(texts, out var leg, out var error));
        Assert.Null(leg);
        Assert.Equal(expected, error);
    }



    [Theory]
    [InlineData("", "The 'Arriving:' part has 1 lines, not 2 or 3.")]
    [InlineData("Arriving:\n08:52 AM Miami Intl (MIA)\nFlight operated by Envoy Air |\nx", "The 'Arriving:' part has 4 lines, not 2 or 3.")]
    [InlineData("Arriving:\n08:52 AM Miami Intl (MIA)\nOperated by Envoy Air", "The operating-carrier line is not 'Flight operated by <carrier> |'.")]
    public void TryRead_when_the_arrival_does_not_read_says_what_and_builds_nothing(string arrivingText, string expected)
    {
        var texts = Codeshare with { ArrivingText = arrivingText };

        Assert.False(LegReader.TryRead(texts, out var leg, out var error));
        Assert.Null(leg);
        Assert.Equal(expected, error);
    }



    [Fact]
    public void TryRead_when_a_part_is_missing_says_it_has_no_lines()
    {
        var texts = Codeshare with { FlightNumberText = null! };

        Assert.False(LegReader.TryRead(texts, out _, out var error));
        Assert.Equal("The flight part has 0 lines, not 3.", error);
    }



    [Fact]
    public void TryRead_when_the_texts_are_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("texts", () => LegReader.TryRead(null!, out _, out _));
    }
}
