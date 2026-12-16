using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Obe.Flights;
using Wolfgang.Barefoot.Obe.Lookups;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Lookups;

/// <summary>
/// A flight-set lookup posts its round trips or one sentence saying why there are none; a
/// cancelled one posts nothing (Barefoot#85, Barefoot#87).
/// </summary>
public sealed class FlightLookupResultsTests
{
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

    private static readonly ItineraryListTexts Step = new
    (
        "PHILADELPHIA (PHL) - ST LUCIA HEWANORRA (UVF)",
        "1 ROUNDTRIP MATCHING YOUR PREFERENCES",
        [
            new ItineraryTexts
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
            ),
        ]
    );



    [Fact]
    public void Refused_when_the_claim_is_sound_gives_nothing()
    {
        Assert.Null(FlightLookupResults.Refused(FlightSet));
    }



    [Fact]
    public void Refused_when_the_claim_is_not_sound_gives_its_error_with_the_attempt()
    {
        var result = FlightLookupResults.Refused(FlightSet with { GatewayAirportCode = "uvf" });

        Assert.NotNull(result);
        Assert.Equal(FlightSet.Attempt, result.Attempt);
        Assert.Null(result.Options);
        Assert.Equal("The gateway airport code is not three capital letters.", result.Error);
    }



    [Fact]
    public void Read_when_the_step_reads_gives_the_round_trips_for_the_room()
    {
        var result = FlightLookupResults.Read(FlightSet, "RP", Step);

        Assert.Equal(FlightSet.Attempt, result.Attempt);
        Assert.Null(result.Error);
        var option = Assert.Single(result.Options!);
        Assert.Equal("RP", option.RoomCategoryCode);
        Assert.Equal(15_750.66m, option.TotalAmount);
    }



    [Fact]
    public void Read_when_the_step_is_for_another_airport_gives_the_error_and_no_round_trips()
    {
        var result = FlightLookupResults.Read(FlightSet with { DepartureAirportCode = "EWR" }, "RP", Step);

        Assert.Null(result.Options);
        Assert.Equal("The Flights step is for PHL to UVF, not EWR to UVF.", result.Error);
    }



    [Fact]
    public void Failed_when_the_lookup_timed_out_gives_the_error()
    {
        var result = FlightLookupResults.Failed(FlightSet, new TimeoutException("The itineraries did not load."), CancellationToken.None);

        Assert.NotNull(result);
        Assert.Null(result.Options);
        Assert.Equal("TimeoutException: The itineraries did not load.", result.Error);
    }



    [Fact]
    public void Failed_when_the_operator_cancelled_gives_nothing()
    {
        using var stop = new CancellationTokenSource();
        stop.Cancel();

        Assert.Null(FlightLookupResults.Failed(FlightSet, new TaskCanceledException(), stop.Token));
    }



    [Fact]
    public void Methods_when_an_argument_is_missing_throw()
    {
        Assert.Throws<ArgumentNullException>("flightSet", () => FlightLookupResults.Refused(null!));
        Assert.Throws<ArgumentNullException>("flightSet", () => FlightLookupResults.Read(null!, "RP", Step));
        Assert.Throws<ArgumentNullException>("roomCategoryCode", () => FlightLookupResults.Read(FlightSet, null!, Step));
        Assert.Throws<ArgumentNullException>("texts", () => FlightLookupResults.Read(FlightSet, "RP", null!));
        Assert.Throws<ArgumentNullException>("flightSet", () => FlightLookupResults.Failed(null!, new TimeoutException(), CancellationToken.None));
        Assert.Throws<ArgumentNullException>("exception", () => FlightLookupResults.Failed(FlightSet, null!, CancellationToken.None));
    }
}
