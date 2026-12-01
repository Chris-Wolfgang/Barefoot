using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Searches;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// "What was searched" says what the run looked up and which filters the digest applied
/// (DESIGN §9).
/// </summary>
public sealed class DigestCriteriaTests
{
    private static SearchedFor Stay
    (
        int nights = 7,
        int adults = 2,
        int children = 0,
        int infants = 0,
        string[]? airports = null,
        Cabin? cabin = null,
        DateOnly? first = null,
        DateOnly? last = null
    )
    {
        return new SearchedFor
        (
            first ?? new DateOnly(2027, 2, 15),
            last ?? new DateOnly(2027, 3, 15),
            nights,
            adults,
            children,
            infants,
            airports ?? [],
            cabin
        );
    }



    [Fact]
    public void Searched_when_the_search_has_flights_names_the_window_the_stay_and_the_airports()
    {
        var line = DigestCriteria.Searched(Stay(airports: ["AAA", "BBB"], cabin: Cabin.Economy));

        Assert.Equal("Check-in Feb 15 – Mar 15, 2027 · 7 nights · 2 adults · flights from AAA and BBB, economy.", line);
    }



    [Fact]
    public void Searched_when_the_search_has_no_flights_says_so()
    {
        var line = DigestCriteria.Searched(Stay(nights: 1, adults: 1));

        Assert.Equal("Check-in Feb 15 – Mar 15, 2027 · 1 night · 1 adult · no flights.", line);
    }



    [Fact]
    public void Searched_when_children_and_infants_travel_counts_them()
    {
        var line = DigestCriteria.Searched(Stay(children: 1, infants: 2));

        Assert.Contains(" · 2 adults, 1 child, 2 infants · ", line, StringComparison.Ordinal);
        Assert.Contains("2 children", DigestCriteria.Searched(Stay(children: 2, infants: 1)), StringComparison.Ordinal);
        Assert.Contains("1 infant ", DigestCriteria.Searched(Stay(children: 2, infants: 1)), StringComparison.Ordinal);
    }



    [Fact]
    public void Searched_when_the_window_spans_two_years_gives_both_years()
    {
        var line = DigestCriteria.Searched(Stay(first: new DateOnly(2026, 12, 20), last: new DateOnly(2027, 1, 10)));

        Assert.StartsWith("Check-in Dec 20, 2026 – Jan 10, 2027 · ", line, StringComparison.Ordinal);
    }



    [Fact]
    public void Searched_when_the_window_is_one_day_gives_one_date()
    {
        var day = new DateOnly(2027, 2, 15);

        Assert.StartsWith("Check-in Feb 15, 2027 · ", DigestCriteria.Searched(Stay(first: day, last: day)), StringComparison.Ordinal);
    }



    [Theory]
    [InlineData(Cabin.Economy, "economy")]
    [InlineData(Cabin.PremiumEconomy, "premium economy")]
    [InlineData(Cabin.Business, "business")]
    [InlineData(Cabin.First, "first")]
    public void Searched_when_a_cabin_is_set_names_it_after_the_airports(Cabin cabin, string name)
    {
        var line = DigestCriteria.Searched(Stay(airports: ["AAA", "BBB", "CCC"], cabin: cabin));

        Assert.EndsWith($" · flights from AAA, BBB and CCC, {name}.", line, StringComparison.Ordinal);
    }



    [Fact]
    public void Searched_when_flights_have_no_cabin_names_the_airport_alone()
    {
        Assert.EndsWith(" · flights from AAA.", DigestCriteria.Searched(Stay(airports: ["AAA"])), StringComparison.Ordinal);
    }



    [Fact]
    public void Showing_when_no_filter_is_set_says_every_room()
    {
        Assert.Equal("Showing: every room.", DigestCriteria.Showing(new ShownFilters()));
    }



    [Fact]
    public void Showing_when_filters_are_set_names_each_in_turn()
    {
        var filters = new ShownFilters
        {
            LevelNames = ["Club", "Butler"],
            ViewNames = ["ocean"],
            MaxTotalAmount = 9000m,
            MaxStopCount = 1,
        };

        Assert.Equal
        (
            "Showing: Club or Butler level · ocean view · up to $9,000 total · up to 1 stop.",
            DigestCriteria.Showing(filters)
        );
    }



    [Fact]
    public void Showing_when_every_filter_is_set_keeps_the_order_of_the_search_page()
    {
        var filters = new ShownFilters
        {
            LevelNames = ["Club"],
            ViewNames = ["garden", "ocean", "pool"],
            TypeNames = ["suite", "villa"],
            RequiredFeatureNames = ["private pool", "soaking tub"],
            MaxTotalAmount = 8999.5m,
            MaxDriveMinutes = 45,
            MaxFlightMinutes = 570,
            MaxStopCount = 2,
        };

        Assert.Equal
        (
            "Showing: Club level · garden, ocean or pool view · suite or villa · private pool · soaking tub"
            + " · up to $8,999.50 total · up to 45 min drive · up to 9 h 30 min flight time · up to 2 stops.",
            DigestCriteria.Showing(filters)
        );
    }



    [Fact]
    public void Showing_when_the_limits_are_round_or_zero_words_them_plainly()
    {
        var line = DigestCriteria.Showing(new ShownFilters { MaxDriveMinutes = 120, MaxStopCount = 0 });

        Assert.Equal("Showing: up to 2 h drive · nonstop.", line);
    }



    [Fact]
    public void Showing_when_given_nothing_throws()
    {
        Assert.Throws<ArgumentNullException>("filters", () => DigestCriteria.Showing(null!));
        Assert.Throws<ArgumentNullException>("searched", () => DigestCriteria.Searched(null!));
    }
}
