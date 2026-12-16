using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Obe.Lookups;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Lookups;

/// <summary>
/// A claim is checked before any of it reaches the page (Barefoot#85).
/// </summary>
public sealed class ClaimChecksTests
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
        ChildCount: 1,
        InfantCount: 1
    );



    [Fact]
    public void TryCheck_when_the_lookup_is_sound_passes_it()
    {
        Assert.True(ClaimChecks.TryCheck(Lookup, out var error));
        Assert.Null(error);
    }



    [Theory]
    [InlineData("slu", 16, 2, 0, 0, "The resort code is not capital letters and digits.")]
    [InlineData("SL'U", 16, 2, 0, 0, "The resort code is not capital letters and digits.")]
    [InlineData("SLU", 9, 2, 0, 0, "The check-out is not after the check-in.")]
    [InlineData("SLU", 8, 2, 0, 0, "The check-out is not after the check-in.")]
    [InlineData("SLU", 16, 0, 0, 0, "There is no adult.")]
    [InlineData("SLU", 16, 2, -1, 0, "A count of guests is negative.")]
    [InlineData("SLU", 16, 2, 0, -1, "A count of guests is negative.")]
    public void TryCheck_when_the_lookup_is_not_sound_says_what(string resort, int checkOutDay, int adults, int children, int infants, string expected)
    {
        var lookup = Lookup with
        {
            ResortCode = resort,
            CheckOut = new DateOnly(2026, 8, checkOutDay),
            AdultCount = adults,
            ChildCount = children,
            InfantCount = infants,
        };

        Assert.False(ClaimChecks.TryCheck(lookup, out var error));
        Assert.Equal(expected, error);
    }



    [Fact]
    public void TryCheck_when_one_adult_travels_passes_it()
    {
        Assert.True(ClaimChecks.TryCheck(Lookup with { AdultCount = 1 }, out var error));
        Assert.Null(error);
    }



    [Fact]
    public void TryCheck_when_the_flight_set_is_sound_passes_it()
    {
        Assert.True(ClaimChecks.TryCheck(FlightSet, out var error));
        Assert.Null(error);
    }



    [Theory]
    [InlineData("", "PHL", "UVF", 16, 2, "The resort code is not capital letters and digits.")]
    [InlineData("SLU", "PH", "UVF", 16, 2, "The departure airport code is not three capital letters.")]
    [InlineData("SLU", "PHL", "uvf", 16, 2, "The gateway airport code is not three capital letters.")]
    [InlineData("SLU", "PHL", "UVF", 9, 2, "The return date is not after the departure date.")]
    [InlineData("SLU", "PHL", "UVF", 16, 0, "There is no adult.")]
    public void TryCheck_when_the_flight_set_is_not_sound_says_what(string resort, string departure, string gateway, int returnDay, int adults, string expected)
    {
        var flightSet = FlightSet with
        {
            ResortCode = resort,
            DepartureAirportCode = departure,
            GatewayAirportCode = gateway,
            ReturnDate = new DateOnly(2026, 8, returnDay),
            AdultCount = adults,
        };

        Assert.False(ClaimChecks.TryCheck(flightSet, out var error));
        Assert.Equal(expected, error);
    }



    [Fact]
    public void TryCheck_when_the_claim_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("lookup", () => ClaimChecks.TryCheck((ClaimedLookup)null!, out _));
        Assert.Throws<ArgumentNullException>("flightSet", () => ClaimChecks.TryCheck((ClaimedFlightSet)null!, out _));
    }
}
