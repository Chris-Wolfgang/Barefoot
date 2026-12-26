using Wolfgang.Barefoot.Business.Searches;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Searches;

/// <summary>
/// A Draft may leave things out, a search that runs may not, a wrong value is refused in every
/// status, and without flights the flight values are dropped (Barefoot#65, #67).
/// </summary>
public sealed class SearchEntryTests
{
    private static readonly DateOnly Today = new(2026, 1, 14);

    private static readonly SearchDefinition Complete = new()
    {
        Name = "  Winter trip ",
        Brand = Brand.Beaches,
        ResortIds = [Guid.Parse("10000000-0000-4000-8000-000000000001")],
        NightCount = 7,
        AdultCount = 2,
        ChildCount = 1,
        WindowKind = WindowKind.Recurring,
        RecurringFirstMonth = 12,
        RecurringFirstDay = 20,
        RecurringLastMonth = 1,
        RecurringLastDay = 5,
        IncludeFlights = true,
        Cabin = Cabin.Economy,
        DepartureAirportIds = [Guid.Parse("20000000-0000-4000-8000-000000000001")],
        MaxFlightMinutes = 480,
        MaxStopCount = 1,
    };

    private static readonly SearchDefinition LeftOut = new()
    {
        Name = "Some day",
        Brand = Brand.NotSet,
        NightCount = 0,
        AdultCount = 0,
        WindowKind = WindowKind.NotSet,
        IncludeFlights = true,
    };



    [Theory]
    [InlineData(SearchStatus.Draft)]
    [InlineData(SearchStatus.Active)]
    [InlineData(SearchStatus.Inactive)]
    public void Of_when_the_definition_is_complete_gives_it_with_the_name_trimmed(SearchStatus status)
    {
        var stored = SearchEntry.Of(Complete, status, Today);

        Assert.Equal("Winter trip", stored.Name);
        Assert.Equal(Complete.DepartureAirportIds, stored.DepartureAirportIds);
        Assert.Equal(Cabin.Economy, stored.Cabin);
    }



    [Fact]
    public void Of_when_a_Draft_leaves_out_everything_it_may_gives_it_as_it_is()
    {
        var stored = SearchEntry.Of(LeftOut, SearchStatus.Draft, Today);

        Assert.Equal(LeftOut with { Name = "Some day" }, stored);
    }



    [Fact]
    public void Of_when_a_Draft_leaves_out_part_of_its_window_gives_it_as_it_is()
    {
        var stored = SearchEntry.Of(Complete with { RecurringLastDay = null }, SearchStatus.Draft, Today);

        Assert.Null(stored.RecurringLastDay);
    }



    [Theory]
    [InlineData(SearchStatus.Active)]
    [InlineData(SearchStatus.Inactive)]
    public void Of_when_a_search_that_is_not_a_Draft_leaves_something_out_refuses_the_first(SearchStatus status)
    {
        var refused = Assert.Throws<ErrorCodeException>(() => SearchEntry.Of(LeftOut, status, Today));

        Assert.Same(SearchErrors.BrandUnknown, refused.Code);
    }



    [Theory]
    [MemberData(nameof(WrongValues))]
    public void Of_when_a_Draft_has_a_wrong_value_refuses_it(SearchDefinition definition, string expected)
    {
        var refused = Assert.Throws<ErrorCodeException>(() => SearchEntry.Of(definition, SearchStatus.Draft, Today));

        Assert.Equal(expected, refused.Code.Name);
    }



    [Fact]
    public void Of_when_flights_are_off_drops_the_flight_values_instead_of_refusing_them()
    {
        var stored = SearchEntry.Of(Complete with { IncludeFlights = false }, SearchStatus.Active, Today);

        Assert.Null(stored.Cabin);
        Assert.Empty(stored.DepartureAirportIds);
        Assert.Null(stored.MaxFlightMinutes);
        Assert.Null(stored.MaxStopCount);
    }



    [Fact]
    public void Of_when_flights_are_on_and_no_airport_is_chosen_refuses_it_once_the_search_runs()
    {
        var withoutAirports = Complete with { DepartureAirportIds = [] };

        var refused = Assert.Throws<ErrorCodeException>(() => SearchEntry.Of(withoutAirports, SearchStatus.Active, Today));

        Assert.Same(SearchErrors.AirportsRequired, refused.Code);
        Assert.Equal("Choose at least one departure airport, or turn flights off.", refused.Message);
        Assert.Empty(SearchEntry.Of(withoutAirports, SearchStatus.Draft, Today).DepartureAirportIds);
    }



    [Fact]
    public void Of_when_the_definition_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("definition", () => SearchEntry.Of(null!, SearchStatus.Draft, Today));
    }



    [Fact]
    public void RequireComplete_when_the_definition_is_complete_lets_it_pass()
    {
        Assert.Null(Record.Exception(() => SearchEntry.RequireComplete(Complete, Today)));
    }



    [Fact]
    public void RequireComplete_when_something_is_left_out_refuses_the_first()
    {
        var refused = Assert.Throws<ErrorCodeException>(() => SearchEntry.RequireComplete(Complete with { ResortIds = [] }, Today));

        Assert.Same(SearchErrors.ResortsRequired, refused.Code);
    }



    public static TheoryData<SearchDefinition, string> WrongValues()
    {
        return new TheoryData<SearchDefinition, string>
        {
            { Complete with { Name = "  " }, "search.name_required" },
            { Complete with { Brand = (Brand)7 }, "search.brand_unknown" },
            { Complete with { NightCount = -1 }, "search.nights_not_positive" },
            { Complete with { NightCount = 61 }, "search.nights_too_many" },
            { Complete with { AdultCount = -2 }, "search.adults_not_positive" },
            { Complete with { WindowKind = (WindowKind)9 }, "search.window_kind_unknown" },
            { Complete with { FirstCheckIn = new DateOnly(2027, 1, 1) }, "search.window_mode_mixed" },
            { Complete with { Brand = Brand.Sandals }, "search.children_need_beaches" },
            { Complete with { Cabin = (Cabin)9 }, "search.cabin_unknown" },
            { Complete with { RunOrder = 100 }, "search.run_order_out_of_range" },
            { Complete with { MaxTotalAmount = 0m }, "search.limit_not_positive" },
        };
    }
}
