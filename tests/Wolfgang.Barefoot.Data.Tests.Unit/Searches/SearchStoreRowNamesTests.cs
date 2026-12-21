using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Searches;
using static Wolfgang.Barefoot.Data.Tests.Unit.Searches.SearchSeed;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Searches;

/// <summary>
/// The list of searches names each search's resorts and departure airports, so that a page of it can
/// be shown without the reference lists (DESIGN §12; Barefoot#73). On SQLite.
/// </summary>
public sealed class SearchStoreRowNamesTests
{
    [Fact]
    public async Task ListAsync_when_a_search_names_resorts_gives_the_short_name_or_the_full_one_in_the_order_of_the_ids()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var winter = await ListedAsync(context, PatsWinter);

        Assert.Equal([AlphaResort, BetaResort], winter.Definition.ResortIds);
        Assert.Equal
        (
            [new SearchResortResponse("Alpha", IsOffline: false), new SearchResortResponse("Beta Example Resort", IsOffline: false)],
            winter.Resorts
        );
    }



    [Fact]
    public async Task ListAsync_when_a_resorts_open_span_is_offline_says_so_of_that_resort_only()
    {
        await using var database = await CreateAsync();
        await using var seed = database.NewContext();
        seed.ResortSpans.AddRange
        (
            Span(300, AlphaResort, ResortSpanStatus.Offline, new DateOnly(2026, 11, 1), ResortSpan.OpenEnd),
            Span(301, BetaResort, ResortSpanStatus.Offline, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31)),
            Span(302, BetaResort, ResortSpanStatus.Online, new DateOnly(2026, 2, 1), ResortSpan.OpenEnd)
        );
        await seed.SaveChangesAsync();
        await using var context = database.NewContext();

        var winter = await ListedAsync(context, PatsWinter);

        Assert.Equal
        (
            [new SearchResortResponse("Alpha", IsOffline: true), new SearchResortResponse("Beta Example Resort", IsOffline: false)],
            winter.Resorts
        );
    }



    [Fact]
    public async Task ListAsync_when_flights_are_on_gives_the_airport_codes_in_order_and_none_when_they_are_off()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var winter = await ListedAsync(context, PatsWinter);
        var spring = await ListedAsync(context, PatsSpring);

        Assert.Equal(["XAA", "XBB"], winter.DepartureAirportCodes);
        Assert.Equal([], spring.DepartureAirportCodes);
    }



    [Fact]
    public async Task FindAsync_when_the_search_names_resorts_and_airports_gives_their_ids_only()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var found = await new SearchStore(context).FindAsync(PatsWinter, Visibility.OnlyOf(Pat), CancellationToken.None);

        var search = Assert.IsType<SearchResponse>(found);
        Assert.Null(search.Resorts);
        Assert.Null(search.DepartureAirportCodes);
    }



    private static async Task<SearchResponse> ListedAsync(BarefootDbContext context, Guid searchId)
    {
        var page = await new SearchStore(context).ListAsync(Visibility.OnlyOf(Pat), new SearchFilter(), Query(), CancellationToken.None);

        return page.Items.Single(search => search.Id == searchId);
    }



    private static ResortSpan Span
    (
        int id,
        Guid resortId,
        ResortSpanStatus status,
        DateOnly from,
        DateOnly to
    )
    {
        return new ResortSpan
        {
            Id = Id(id),
            ResortId = resortId,
            Status = status,
            EffDate = from,
            EndDate = to,
        };
    }
}
