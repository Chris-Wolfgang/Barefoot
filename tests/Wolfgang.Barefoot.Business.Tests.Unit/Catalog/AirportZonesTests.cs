using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Catalog;

/// <summary>
/// An Admin sets an airport's time zone, which resolves the Open issue raised about it (Barefoot#92).
/// </summary>
public sealed class AirportZonesTests
{
    private static readonly Guid Field = Guid.Parse("10000000-0000-4000-8000-000000000005");

    private static readonly Guid Other = Guid.Parse("10000000-0000-4000-8000-000000000006");

    private static readonly Guid Admin = Guid.Parse("20000000-0000-4000-8000-000000000001");

    private static readonly DateTimeOffset Now = new(2026, 12, 12, 9, 0, 0, TimeSpan.Zero);

    private readonly InMemoryReferenceDataStore _store = new();

    private readonly InMemoryIssueStore _issues = new();

    private readonly AirportZones _zones;



    public AirportZonesTests()
    {
        _store.Hold(Airport(Field, 3));
        _zones = new AirportZones(_store, _issues, TestClock.At(Now));
    }



    [Fact]
    public async Task SetAsync_when_the_zone_is_known_stores_it_trimmed_and_answers_the_new_version()
    {
        var airport = await _zones.SetAsync(Field, 3, new SetAirportTimeZoneRequest("  America/St_Vincent "), CancellationToken.None);

        Assert.Equal(("America/St_Vincent", 4L), (airport.TimeZoneId, airport.Version));
    }



    [Fact]
    public async Task SetAsync_when_stored_resolves_only_the_open_issue_about_that_airport()
    {
        await RaiseAsync(Field);
        await RaiseAsync(Other);

        await _zones.SetAsync(Field, 3, new SetAirportTimeZoneRequest("America/St_Vincent"), CancellationToken.None);

        Assert.Equal([Other], _issues.Open.Select(issue => issue.TargetId));
    }



    [Fact]
    public async Task SetAsync_when_the_zone_is_unknown_refuses_it_and_resolves_nothing()
    {
        await RaiseAsync(Field);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _zones.SetAsync(Field, 3, new SetAirportTimeZoneRequest("Eastern Standard Time"), CancellationToken.None));

        Assert.Same(ReferenceErrors.TimeZoneUnknown, refused.Code);
        Assert.Single(_issues.Open);
    }



    [Fact]
    public async Task SetAsync_when_there_is_no_such_airport_is_not_found_naming_it_and_resolves_nothing()
    {
        await RaiseAsync(Other);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _zones.SetAsync(Other, 3, new SetAirportTimeZoneRequest("America/St_Vincent"), CancellationToken.None));

        Assert.Same(ReferenceErrors.AirportNotFound, refused.Code);
        Assert.Equal($"There is no airport {Other}.", refused.Message);
        Assert.Single(_issues.Open);
    }



    [Fact]
    public async Task SetAsync_when_the_airport_changed_since_it_was_read_fails_the_precondition_and_resolves_nothing()
    {
        await RaiseAsync(Field);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _zones.SetAsync(Field, 2, new SetAirportTimeZoneRequest("America/St_Vincent"), CancellationToken.None));

        Assert.Same(PreconditionErrors.Failed, refused.Code);
        Assert.Single(_issues.Open);
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("store", () => new AirportZones(null!, _issues, TestClock.At(Now)));
        Assert.Throws<ArgumentNullException>("issues", () => new AirportZones(_store, null!, TestClock.At(Now)));
        Assert.Throws<ArgumentNullException>("clock", () => new AirportZones(_store, _issues, null!));
    }



    private Task<bool> RaiseAsync(Guid airportId)
    {
        return _issues.RaiseAsync
        (
            new NewIssue
            {
                UserId = Admin,
                Kind = IssueKind.AirportWithoutTimeZone,
                Subject = "An airport has no time zone.",
                ResolvesWhen = "An Admin sets its zone.",
                TargetId = airportId,
                RaisedUtc = Now.AddHours(-1),
            },
            CancellationToken.None
        );
    }



    private static AirportResponse Airport(Guid id, long version)
    {
        return new AirportResponse(id, "GGG", "Example International", "Example City", TimeZoneId: null, IsDeparture: true, IsGateway: false, new DateTimeOffset(2026, 11, 4, 6, 40, 0, TimeSpan.Zero), SearchCount: 2, version);
    }
}
