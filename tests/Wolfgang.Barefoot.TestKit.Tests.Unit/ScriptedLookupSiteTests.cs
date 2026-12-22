using System.Runtime.CompilerServices;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Contracts.Searches;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class ScriptedLookupSiteTests
{
    private static readonly ClaimedLookup Lookup = new
    (
        Guid.Parse("10000000-0000-4000-8000-000000000001"),
        Guid.Parse("20000000-0000-4000-8000-000000000002"),
        DateTimeOffset.UnixEpoch,
        "AAA",
        new DateOnly(2027, 3, 1),
        new DateOnly(2027, 3, 8),
        2,
        0,
        0
    );

    private static readonly ClaimedFlightSet FlightSet = new
    (
        Guid.Parse("30000000-0000-4000-8000-000000000003"),
        Guid.Parse("40000000-0000-4000-8000-000000000004"),
        DateTimeOffset.UnixEpoch,
        "AAA",
        "BBB",
        "CCC",
        new DateOnly(2027, 3, 1),
        new DateOnly(2027, 3, 8),
        Cabin.Economy,
        2,
        0,
        0
    );



    [Fact]
    public async Task LookUpRoomsAsync_when_asked_records_the_lookup_and_gives_the_scripted_answer_with_the_token()
    {
        using var stop = new CancellationTokenSource();
        var given = new StrongBox<CancellationToken>(CancellationToken.None);
        var site = new ScriptedLookupSite
        (
            (lookup, token) =>
            {
                given.Value = token;
                return Task.FromResult(new RoomsResult(lookup.Attempt, Rooms: null, "read failed"));
            },
            ScriptedLookupSite.NoFlightSetExpected
        );

        var result = await site.LookUpRoomsAsync(Lookup, stop.Token);

        Assert.Equal(new RoomsResult(Lookup.Attempt, Rooms: null, "read failed"), result);
        Assert.Equal(stop.Token, given.Value);
        Assert.Equal([Lookup], site.RoomLookups);
        Assert.Empty(site.FlightLookups);
    }



    [Fact]
    public async Task LookUpFlightsAsync_when_asked_records_the_flight_set_and_gives_the_scripted_answer_with_the_token()
    {
        using var stop = new CancellationTokenSource();
        var given = new StrongBox<CancellationToken>(CancellationToken.None);
        var site = new ScriptedLookupSite
        (
            ScriptedLookupSite.NoRoomLookupExpected,
            (flightSet, token) =>
            {
                given.Value = token;
                return Task.FromResult(new FlightsResult(flightSet.Attempt, Options: null, Error: null, "not offered"));
            }
        );

        var result = await site.LookUpFlightsAsync(FlightSet, stop.Token);

        Assert.Equal("not offered", result.NotAvailable);
        Assert.Equal(stop.Token, given.Value);
        Assert.Equal([FlightSet], site.FlightLookups);
        Assert.Empty(site.RoomLookups);
    }



    [Fact]
    public async Task FindingNothing_when_asked_gives_empty_lists_with_each_attempt()
    {
        var site = ScriptedLookupSite.FindingNothing();

        var rooms = await site.LookUpRoomsAsync(Lookup, CancellationToken.None);
        var flights = await site.LookUpFlightsAsync(FlightSet, CancellationToken.None);

        Assert.Equal(Lookup.Attempt, rooms.Attempt);
        Assert.Empty(rooms.Rooms!);
        Assert.Null(rooms.Error);
        Assert.Equal(FlightSet.Attempt, flights.Attempt);
        Assert.Empty(flights.Options!);
        Assert.Null(flights.Error);
    }



    [Fact]
    public async Task FindingNothing_when_asked_twice_gives_two_sites_that_record_apart()
    {
        var first = ScriptedLookupSite.FindingNothing();
        var second = ScriptedLookupSite.FindingNothing();

        await second.LookUpRoomsAsync(Lookup, CancellationToken.None);
        await second.LookUpFlightsAsync(FlightSet, CancellationToken.None);

        Assert.Empty(first.RoomLookups);
        Assert.Empty(first.FlightLookups);
        Assert.Single(second.RoomLookups);
        Assert.Single(second.FlightLookups);
    }



    [Fact]
    public async Task NoRoomLookupExpected_when_asked_throws_naming_the_request()
    {
        var site = new ScriptedLookupSite(ScriptedLookupSite.NoRoomLookupExpected, ScriptedLookupSite.NoFlightSetExpected);

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => site.LookUpRoomsAsync(Lookup, CancellationToken.None));

        Assert.Equal($"No room lookup was expected, but request {Lookup.RequestId} was asked for.", thrown.Message);
    }



    [Fact]
    public async Task NoFlightSetExpected_when_asked_throws_naming_the_flight_set()
    {
        var site = new ScriptedLookupSite(ScriptedLookupSite.NoRoomLookupExpected, ScriptedLookupSite.NoFlightSetExpected);

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => site.LookUpFlightsAsync(FlightSet, CancellationToken.None));

        Assert.Equal($"No flight set was expected, but flight set {FlightSet.FlightSetId} was asked for.", thrown.Message);
    }
}
