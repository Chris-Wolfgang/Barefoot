using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Obe.Lookups;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Lookups;

public sealed class SiteLimitsTests
{
    [Fact]
    public void Guests_when_two_adults_allows_them()
    {
        Assert.Null(SiteLimits.Guests(2, 0, 0));
    }



    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(3, 0, 0)]
    [InlineData(2, 1, 0)]
    [InlineData(2, 0, 1)]
    public void Guests_when_not_two_adults_says_why(int adults, int children, int infants)
    {
        Assert.Equal
        (
            "Only two adults can be looked up yet: how the site's form chooses guests has not been captured (docs/API-NOTES.md, open point 3).",
            SiteLimits.Guests(adults, children, infants)
        );
    }



    [Fact]
    public void NotListed_when_given_a_code_names_it()
    {
        Assert.Equal("The booking site does not list the resort SLU.", SiteLimits.NotListed("SLU"));
    }



    [Fact]
    public void CabinError_when_economy_allows_it()
    {
        Assert.Null(SiteLimits.CabinError(Cabin.Economy));
    }



    [Theory]
    [InlineData(Cabin.PremiumEconomy)]
    [InlineData(Cabin.Business)]
    [InlineData(Cabin.First)]
    public void CabinError_when_not_economy_says_why(Cabin cabin)
    {
        Assert.Equal
        (
            "Only economy can be looked up yet: where the site's form chooses a cabin has not been captured (docs/API-NOTES.md, open point 4).",
            SiteLimits.CabinError(cabin)
        );
    }



    [Fact]
    public void NoRoomToReachFlights_when_asked_names_the_resort()
    {
        Assert.Equal
        (
            "Every room at the resort SLU is sold out for these dates, so no room leads to the flights.",
            SiteLimits.NoRoomToReachFlights("SLU")
        );
    }
}
