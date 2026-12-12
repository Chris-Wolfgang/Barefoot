using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Results;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Results;

/// <summary>
/// The result service pages the round trips of a flight set the caller sees, the cheapest first,
/// a page as large as the setting says unless the caller asks (DESIGN §6; Barefoot#97).
/// </summary>
public sealed class ResultServiceFlightOptionsTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Mine = Guid.Parse("40000000-0000-4000-8000-000000000010");

    private static readonly Guid FromHome = Guid.Parse("80000000-0000-4000-8000-000000000001");

    private static readonly Guid Cheap = Guid.Parse("90000000-0000-4000-8000-000000000001");

    private static readonly Guid Middle = Guid.Parse("90000000-0000-4000-8000-000000000002");

    private static readonly Guid Dear = Guid.Parse("90000000-0000-4000-8000-000000000003");

    private readonly InMemoryResultStore _store = new();

    private readonly InMemorySettings _settings = new();

    private readonly TestCaller _caller = new() { PersonId = Pat, Roles = [AppRoles.Editor] };

    private readonly ResultService _service;



    public ResultServiceFlightOptionsTests()
    {
        _store.HoldSearch(Mine, Pat);
        _store.HoldFlightSet(FromHome, Mine, [Option(Dear, 1400m), Option(Cheap, 1100m), Option(Middle, 1250m)]);
        _service = new ResultService(_store, new InMemoryDigestSource(), _caller, _settings);
    }



    [Fact]
    public async Task ListFlightOptionsAsync_when_no_size_is_asked_gives_the_cheapest_first_a_page_the_setting_long()
    {
        _settings.Set(ResultSettings.FlightOptionsPageSize, 2);

        var page = await _service.ListFlightOptionsAsync(FromHome, new PageRequest(), CancellationToken.None);

        Assert.Equal([Cheap, Middle], page.Items.Select(option => option.Id));
        Assert.Equal(3, page.TotalCount);
        Assert.NotNull(page.NextCursor);
    }



    [Fact]
    public async Task ListFlightOptionsAsync_when_the_next_page_is_asked_gives_the_rest()
    {
        _settings.Set(ResultSettings.FlightOptionsPageSize, 2);
        var first = await _service.ListFlightOptionsAsync(FromHome, new PageRequest(), CancellationToken.None);

        var next = await _service.ListFlightOptionsAsync(FromHome, new PageRequest(After: first.NextCursor), CancellationToken.None);

        Assert.Equal([Dear], next.Items.Select(option => option.Id));
        Assert.Equal(2, next.FirstItemIndex);
        Assert.Null(next.NextCursor);
    }



    [Fact]
    public async Task ListFlightOptionsAsync_when_a_size_is_asked_uses_it_over_the_setting()
    {
        _settings.Set(ResultSettings.FlightOptionsPageSize, 1);

        var page = await _service.ListFlightOptionsAsync(FromHome, new PageRequest(Size: 3), CancellationToken.None);

        Assert.Equal(3, page.Items.Count);
    }



    [Fact]
    public async Task ListFlightOptionsAsync_when_the_dearest_first_is_asked_gives_it()
    {
        var page = await _service.ListFlightOptionsAsync(FromHome, new PageRequest(Sort: "-fareAmount"), CancellationToken.None);

        Assert.Equal([Dear, Middle, Cheap], page.Items.Select(option => option.Id));
        Assert.Equal(1400m, page.Items[0].FareAmount);
    }



    [Fact]
    public async Task ListFlightOptionsAsync_when_the_sort_is_unknown_is_malformed()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.ListFlightOptionsAsync(FromHome, new PageRequest(Sort: "totalAmount"), CancellationToken.None));

        Assert.Same(PageErrors.Malformed, refused.Code);
    }



    [Fact]
    public async Task ListFlightOptionsAsync_when_the_set_is_not_seen_is_not_found_naming_it()
    {
        _caller.PersonId = Kim;

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.ListFlightOptionsAsync(FromHome, new PageRequest(), CancellationToken.None));

        Assert.Same(ResultErrors.FlightSetNotFound, refused.Code);
        Assert.Equal($"There is no flight set {FromHome}.", refused.Message);
    }



    [Fact]
    public async Task ListFlightOptionsAsync_when_given_no_page_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("page", () => _service.ListFlightOptionsAsync(FromHome, null!, CancellationToken.None));
    }



    private static StoredFlightOption Option(Guid id, decimal fare)
    {
        var way = new StoredFlightDirection
        (
            [
                new StoredFlightLeg
                (
                    new FoundLeg(new DateOnly(2027, 1, 9), new TimeOnly(8, 0), "AAA", DepartureTimeZoneId: null, new TimeOnly(11, 35), "GGG", ArrivalTimeZoneId: null, IsOvernight: false),
                    "Example Air",
                    "EX123",
                    "Example Regional",
                    "Main Cabin"
                ),
            ],
            IsOvernight: false
        );

        return new StoredFlightOption(id, fare, way, way);
    }
}
