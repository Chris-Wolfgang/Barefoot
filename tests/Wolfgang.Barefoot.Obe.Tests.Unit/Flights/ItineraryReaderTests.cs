using Wolfgang.Barefoot.Obe.Flights;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Flights;

/// <summary>
/// An itinerary card is read exactly and each direction has to hold together (DESIGN §3;
/// Barefoot#84, Barefoot#85). The legs are the ones captured for docs/API-NOTES.md.
/// </summary>
public sealed class ItineraryReaderTests
{
    private static readonly LegTexts PhlToMia = new
    (
        "American Airlines Flight # 1252\nSunday, Aug 09, 2026\nStandard Economy (Q)",
        "Departing:\n06:00 AM Philadelphia Intl Arpt (PHL)",
        "Arriving:\n08:52 AM Miami Intl (MIA)\nFlight operated by American Airlines |"
    );

    private static readonly LegTexts MiaToUvf = new
    (
        "American Airlines Flight # 1335\nSunday, Aug 09, 2026\nStandard Economy (Q)",
        "Departing:\n10:05 AM Miami Intl (MIA)",
        "Arriving:\n01:49 PM Hewanorra Intl (UVF)"
    );

    private static readonly LegTexts UvfToClt = new
    (
        "American Airlines Flight # 823\nSunday, Aug 16, 2026\nStandard Economy (Q)",
        "Departing:\n03:29 PM Hewanorra Intl (UVF)",
        "Arriving:\n08:30 PM Douglas International Arpt (CLT)"
    );

    private static readonly LegTexts CltToPhl = new
    (
        "American Airlines Flight # 1827\nSunday, Aug 16, 2026 - Overnight Flight\nStandard Economy (Q)",
        "Departing:\n10:25 PM Douglas International Arpt (CLT)",
        "Arriving:\n12:06 AM Philadelphia Intl Arpt (PHL)"
    );

    private static readonly ItineraryTexts Card = new
    (
        "$15,750.66",
        new DirectionTexts("1 Stop", OvernightText: null, [PhlToMia, MiaToUvf]),
        new DirectionTexts("1 Stop", "- Overnight", [UvfToClt, CltToPhl])
    );



    [Fact]
    public void TryRead_when_the_card_holds_together_builds_the_itinerary()
    {
        Assert.True(ItineraryReader.TryRead(Card, "RP", out var itinerary, out var error));
        Assert.Null(error);
        Assert.Equal(15_750.66m, itinerary.TotalAmount);
        Assert.Equal("RP", itinerary.RoomCategoryCode);
        Assert.Equal(["PHL", "MIA"], itinerary.Outbound.Legs.Select(leg => leg.DepartureAirportCode));
        Assert.False(itinerary.Outbound.IsOvernight);
        Assert.Equal(["UVF", "CLT"], itinerary.Return.Legs.Select(leg => leg.DepartureAirportCode));
        Assert.True(itinerary.Return.IsOvernight);
    }



    [Fact]
    public void TryRead_when_a_direction_is_nonstop_builds_it_with_one_leg()
    {
        var card = Card with
        {
            Outbound = new DirectionTexts("0 Stops", OvernightText: null, [PhlToMia]),
        };

        Assert.True(ItineraryReader.TryRead(card, "RP", out var itinerary, out _));
        Assert.Single(itinerary.Outbound.Legs);
    }



    [Theory]
    [InlineData("15,750.66")]
    [InlineData("$15,750.6")]
    [InlineData("ROOM + FLIGHTS (USD) $15,750.66")]
    public void TryRead_when_the_total_does_not_read_says_so(string priceText)
    {
        AssertRefused(Card with { PriceText = priceText }, "The room-and-flights total is not one amount in dollars.");
    }



    [Fact]
    public void TryRead_when_a_direction_has_no_legs_says_so()
    {
        AssertRefused
        (
            Card with { Return = new DirectionTexts("0 Stops", OvernightText: null, []) },
            "The return direction has no legs."
        );
    }



    [Fact]
    public void TryRead_when_a_direction_is_missing_says_it_has_no_legs()
    {
        AssertRefused(Card with { Outbound = null! }, "The outbound direction has no legs.");
    }



    [Fact]
    public void TryRead_when_the_stops_do_not_read_says_so()
    {
        AssertRefused
        (
            Card with { Outbound = Card.Outbound with { StopsText = "Nonstop" } },
            "The outbound stops are not a count of stops."
        );
    }



    [Fact]
    public void TryRead_when_the_stops_disagree_with_the_legs_says_so()
    {
        AssertRefused
        (
            Card with { Outbound = Card.Outbound with { StopsText = "0 Stops" } },
            "The outbound direction says 0 stops and has 2 legs."
        );
    }



    [Fact]
    public void TryRead_when_the_overnight_mark_is_another_text_says_so()
    {
        AssertRefused
        (
            Card with { Return = Card.Return with { OvernightText = "Overnight" } },
            "The return overnight mark is not '- Overnight'."
        );
    }



    [Fact]
    public void TryRead_when_a_leg_does_not_read_names_the_leg()
    {
        var broken = MiaToUvf with { DepartingText = "Departing:\n10:05 AM Miami Intl" };

        AssertRefused
        (
            Card with { Outbound = Card.Outbound with { Legs = [PhlToMia, broken] } },
            "Leg 2 of the outbound direction: The 'Departing:' line is not a time and an airport."
        );
    }



    [Fact]
    public void TryRead_when_the_legs_do_not_connect_says_where()
    {
        AssertRefused
        (
            Card with { Outbound = Card.Outbound with { Legs = [PhlToMia, UvfToClt] } },
            "Leg 2 of the outbound direction leaves UVF, not MIA where leg 1 arrived."
        );
    }



    [Fact]
    public void TryRead_when_the_texts_or_the_room_are_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("texts", () => ItineraryReader.TryRead(null!, "RP", out _, out _));
        Assert.Throws<ArgumentNullException>("roomCategoryCode", () => ItineraryReader.TryRead(Card, null!, out _, out _));
    }



    private static void AssertRefused(ItineraryTexts texts, string expected)
    {
        Assert.False(ItineraryReader.TryRead(texts, "RP", out var itinerary, out var error));
        Assert.Null(itinerary);
        Assert.Equal(expected, error);
    }
}
