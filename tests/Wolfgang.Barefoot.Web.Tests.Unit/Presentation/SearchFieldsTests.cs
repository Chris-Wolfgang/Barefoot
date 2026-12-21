using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Web.Presentation;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Presentation;

/// <summary>Which field an answer of the API is about, and what a person calls what is missing.</summary>
public sealed class SearchFieldsTests
{
    [Theory]
    [InlineData("search.name_required", "Name")]
    [InlineData("search.name_too_long", "Name")]
    [InlineData("search.name_taken", "Name")]
    [InlineData("search.brand_unknown", "Brand")]
    [InlineData("search.window_kind_unknown", "WindowKind")]
    [InlineData("search.window_dates_reversed", "LastCheckIn")]
    [InlineData("search.window_too_long", "LastCheckIn")]
    [InlineData("search.nights_not_positive", "NightCount")]
    [InlineData("search.nights_too_many", "NightCount")]
    [InlineData("search.adults_not_positive", "AdultCount")]
    [InlineData("search.resorts_required", "ResortIds")]
    [InlineData("search.cabin_required", "Cabin")]
    [InlineData("search.cabin_unknown", "Cabin")]
    [InlineData("search.airports_required", "DepartureAirportIds")]
    [InlineData("search.travellers_too_many", null)]
    [InlineData("search.choice_unknown", null)]
    [InlineData(null, null)]
    public void Of_when_given_a_code_names_the_one_field_it_is_about(string? code, string? expected)
    {
        Assert.Equal(expected, SearchFields.Of(code));
    }



    [Fact]
    public void Named_when_everything_is_left_out_names_each_once()
    {
        var bare = new SearchDefinition { Name = "Idea", Brand = Brand.NotSet, NightCount = 0, AdultCount = 0, WindowKind = WindowKind.Recurring, IncludeFlights = true };

        Assert.Equal("brand, resorts, nights, adults, check-in window, cabin, departure airports", SearchFields.Named(SearchCompleteness.LeftOutOf(bare)));
        Assert.Equal("check-in window", SearchFields.Named(SearchCompleteness.LeftOutOf(bare with { Brand = Brand.Sandals, NightCount = 1, AdultCount = 1, ResortIds = [Guid.NewGuid()], IncludeFlights = false, WindowKind = WindowKind.NotSet })));
    }
}
