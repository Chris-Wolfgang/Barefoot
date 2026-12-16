using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Obe.Lookups;
using Wolfgang.Barefoot.Obe.Rooms;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Lookups;

/// <summary>
/// A room lookup posts its rooms or one sentence saying why there are none; a cancelled one posts
/// nothing (Barefoot#85, Barefoot#87).
/// </summary>
public sealed class RoomLookupResultsTests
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

    private static readonly RoomCardTexts Card = new("Caribbean Luxury Oceanview", "Luxury Level", "LX", "$9,120", StatusText: null);



    [Fact]
    public void Refused_when_the_claim_is_sound_gives_nothing()
    {
        Assert.Null(RoomLookupResults.Refused(Lookup));
    }



    [Fact]
    public void Refused_when_the_claim_is_not_sound_gives_its_error_with_the_attempt()
    {
        var result = RoomLookupResults.Refused(Lookup with { AdultCount = 0 });

        Assert.NotNull(result);
        Assert.Equal(Lookup.Attempt, result.Attempt);
        Assert.Null(result.Rooms);
        Assert.Equal("There is no adult.", result.Error);
    }



    [Fact]
    public void Read_when_the_list_reads_gives_the_rooms()
    {
        var result = RoomLookupResults.Read(Lookup, [Card]);

        Assert.Equal(Lookup.Attempt, result.Attempt);
        Assert.Null(result.Error);
        Assert.Equal(["LX"], result.Rooms!.Select(room => room.CategoryCode));
    }



    [Fact]
    public void Read_when_the_list_does_not_read_gives_the_error_and_no_rooms()
    {
        var result = RoomLookupResults.Read(Lookup, [Card, Card]);

        Assert.Null(result.Rooms);
        Assert.Equal("Card 2 repeats the category code LX.", result.Error);
    }



    [Fact]
    public void Failed_when_the_lookup_timed_out_gives_the_error()
    {
        var result = RoomLookupResults.Failed(Lookup, new TimeoutException("The room list did not load."), CancellationToken.None);

        Assert.NotNull(result);
        Assert.Null(result.Rooms);
        Assert.Equal("TimeoutException: The room list did not load.", result.Error);
    }



    [Fact]
    public void Failed_when_the_operator_cancelled_gives_nothing()
    {
        using var stop = new CancellationTokenSource();
        stop.Cancel();

        Assert.Null(RoomLookupResults.Failed(Lookup, new OperationCanceledException(stop.Token), stop.Token));
    }



    [Fact]
    public void Methods_when_an_argument_is_missing_throw()
    {
        Assert.Throws<ArgumentNullException>("lookup", () => RoomLookupResults.Refused(null!));
        Assert.Throws<ArgumentNullException>("lookup", () => RoomLookupResults.Read(null!, [Card]));
        Assert.Throws<ArgumentNullException>("cards", () => RoomLookupResults.Read(Lookup, null!));
        Assert.Throws<ArgumentNullException>("lookup", () => RoomLookupResults.Failed(null!, new TimeoutException(), CancellationToken.None));
        Assert.Throws<ArgumentNullException>("exception", () => RoomLookupResults.Failed(Lookup, null!, CancellationToken.None));
        Assert.Throws<ArgumentNullException>("exception", () => LookupEndings.Describe(null!));
    }
}
