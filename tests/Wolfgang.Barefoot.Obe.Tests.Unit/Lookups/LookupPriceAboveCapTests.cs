using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Obe.Flights;
using Wolfgang.Barefoot.Obe.Lookups;
using Wolfgang.Barefoot.Obe.Rooms;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Lookups;

/// <summary>
/// A lookup with a card priced above $99,999.99 posts the rest of its cards and names the skipped
/// one, instead of failing (Barefoot#916).
/// </summary>
public sealed class LookupPriceAboveCapTests
{
    private static readonly ClaimedLookup Lookup = new
    (
        Guid.NewGuid(),
        Guid.NewGuid(),
        DateTimeOffset.UnixEpoch,
        "SLU",
        new DateOnly(2026, 8, 9),
        new DateOnly(2026, 8, 16),
        AdultCount: 2,
        ChildCount: 0,
        InfantCount: 0
    );

    private static readonly ClaimedFlightSet FlightSet = new
    (
        Guid.NewGuid(),
        Guid.NewGuid(),
        DateTimeOffset.UnixEpoch,
        "SLU",
        "PHL",
        "UVF",
        new DateOnly(2026, 8, 9),
        new DateOnly(2026, 8, 16),
        default,
        AdultCount: 2,
        ChildCount: 0,
        InfantCount: 0
    );

    private static readonly RoomCardTexts Room = new("Caribbean Luxury Oceanview", "Luxury Level", "LX", "$9,120", StatusText: null);

    private static readonly ItineraryTexts Card = new
    (
        "$15,750.66",
        new DirectionTexts
        (
            "0 Stops",
            OvernightText: null,
            [
                new LegTexts
                (
                    "American Airlines Flight # 1252\nSunday, Aug 09, 2026\nStandard Economy (Q)",
                    "Departing:\n06:00 AM Philadelphia Intl Arpt (PHL)",
                    "Arriving:\n01:49 PM Hewanorra Intl (UVF)"
                ),
            ]
        ),
        new DirectionTexts
        (
            "0 Stops",
            OvernightText: null,
            [
                new LegTexts
                (
                    "American Airlines Flight # 823\nSunday, Aug 16, 2026\nStandard Economy (Q)",
                    "Departing:\n03:29 PM Hewanorra Intl (UVF)",
                    "Arriving:\n08:30 PM Philadelphia Intl Arpt (PHL)"
                ),
            ]
        )
    );



    [Fact]
    public void Read_when_a_room_card_is_above_the_cap_posts_the_other_rooms_and_names_it()
    {
        var result = RoomLookupResults.Read(Lookup, [Room, Room with { CodeText = "OV", PriceText = "$100,000" }]);

        Assert.Equal(Lookup.Attempt, result.Attempt);
        Assert.Null(result.Error);
        Assert.Equal(["LX"], result.Rooms!.Select(room => room.CategoryCode));
        Assert.Equal([new SkippedPrice(2, "OV", "$100,000")], result.SkippedPrices);
    }



    [Fact]
    public void Read_when_no_room_card_is_above_the_cap_names_none()
    {
        Assert.Null(RoomLookupResults.Read(Lookup, [Room]).SkippedPrices);
    }



    [Fact]
    public void Read_when_a_round_trip_is_above_the_cap_posts_the_others_and_names_it()
    {
        var step = new ItineraryListTexts
        (
            "PHILADELPHIA (PHL) - ST LUCIA HEWANORRA (UVF)",
            "2 ROUNDTRIPS MATCHING YOUR PREFERENCES",
            [Card with { PriceText = "$1,000,000.00" }, Card]
        );

        var result = FlightLookupResults.Read(FlightSet, "LX", step);

        Assert.Equal(FlightSet.Attempt, result.Attempt);
        Assert.Null(result.Error);
        Assert.Equal([15_750.66m], result.Options!.Select(option => option.TotalAmount));
        Assert.Equal([new SkippedPrice(1, "LX", "$1,000,000.00")], result.SkippedPrices);
    }



    [Fact]
    public void Read_when_no_round_trip_is_above_the_cap_names_none()
    {
        var step = new ItineraryListTexts("PHILADELPHIA (PHL) - ST LUCIA HEWANORRA (UVF)", "1 ROUNDTRIP MATCHING YOUR PREFERENCES", [Card]);

        Assert.Null(FlightLookupResults.Read(FlightSet, "LX", step).SkippedPrices);
    }
}
