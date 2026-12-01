using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryDigestSourceTests
{
    private static readonly Guid RunId = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid Earlier = Guid.Parse("5a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid Mine = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");

    private static readonly Guid Theirs = Guid.Parse("8c93a4b5-c6d7-4e8f-b90a-1b2c3d4e5f60");

    private static readonly DateOnly CheckIn = new(2027, 2, 15);

    private readonly InMemoryDigestSource _source = new();



    [Fact]
    public async Task ReadSearchAsync_when_the_search_is_held_for_the_run_gives_it_and_nothing_otherwise()
    {
        var search = Search();
        _source.Hold(RunId, search);

        Assert.Same(search, await _source.ReadSearchAsync(RunId, Mine, CancellationToken.None));
        Assert.Null(await _source.ReadSearchAsync(RunId, Theirs, CancellationToken.None));
        Assert.Null(await _source.ReadSearchAsync(Earlier, Mine, CancellationToken.None));
    }



    [Fact]
    public async Task ReadRoomsAsync_when_rooms_and_round_trips_are_held_gives_them_for_that_run_and_search()
    {
        IReadOnlyList<FoundRoom> rooms = [Room()];
        IReadOnlyList<FoundFare> fares = [Fare()];
        _source.HoldFound(RunId, Mine, rooms, fares);

        Assert.Same(rooms, await _source.ReadRoomsAsync(RunId, Mine, CancellationToken.None));
        Assert.Same(fares, await _source.ReadFaresAsync(RunId, Mine, CancellationToken.None));
        Assert.Empty(await _source.ReadRoomsAsync(Earlier, Mine, CancellationToken.None));
        Assert.Empty(await _source.ReadFaresAsync(RunId, Theirs, CancellationToken.None));
    }



    [Fact]
    public async Task ReadFaresAsync_when_only_rooms_are_held_gives_no_round_trips()
    {
        _source.HoldFound(RunId, Mine, [Room()]);

        Assert.Single(await _source.ReadRoomsAsync(RunId, Mine, CancellationToken.None));
        Assert.Empty(await _source.ReadFaresAsync(RunId, Mine, CancellationToken.None));
    }



    [Fact]
    public async Task ReadProgressAsync_when_counts_are_held_gives_them_and_zeroes_otherwise()
    {
        var progress = new DigestProgress(3, 4, 1, 2);
        _source.HoldProgress(RunId, Mine, progress);

        Assert.Same(progress, await _source.ReadProgressAsync(RunId, Mine, CancellationToken.None));
        Assert.Equal(new DigestProgress(0, 0, 0, 0), await _source.ReadProgressAsync(RunId, Theirs, CancellationToken.None));
    }



    [Fact]
    public async Task ReadPreviousRunAsync_when_a_run_before_is_named_gives_it_and_nothing_otherwise()
    {
        _source.HoldPreviousRun(RunId, Mine, Earlier);

        Assert.Equal(Earlier, await _source.ReadPreviousRunAsync(RunId, Mine, CancellationToken.None));
        Assert.Null(await _source.ReadPreviousRunAsync(RunId, Theirs, CancellationToken.None));
        Assert.Null(await _source.ReadPreviousRunAsync(Earlier, Mine, CancellationToken.None));
    }



    [Fact]
    public void Hold_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("search", () => _source.Hold(RunId, null!));
        Assert.Throws<ArgumentNullException>("rooms", () => _source.HoldFound(RunId, Mine, null!));
        Assert.Throws<ArgumentNullException>("progress", () => _source.HoldProgress(RunId, Mine, null!));
    }



    [Fact]
    public async Task ReadSearchAsync_when_a_call_is_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => _source.ReadSearchAsync(RunId, Mine, cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _source.ReadRoomsAsync(RunId, Mine, cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _source.ReadFaresAsync(RunId, Mine, cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _source.ReadProgressAsync(RunId, Mine, cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _source.ReadPreviousRunAsync(RunId, Mine, cancelled.Token));
    }



    private static DigestSearch Search()
    {
        return new DigestSearch
        {
            SearchId = Mine,
            Name = "Winter week",
            OwnerId = Guid.Parse("9d04b5c6-d7e8-4f90-8a1b-2c3d4e5f6071"),
            OwnerAddress = "lee@example.com",
            ExtraAddresses = [],
            RunStartedUtc = new DateTimeOffset(2026, 11, 4, 6, 0, 0, TimeSpan.Zero),
            FirstCheckIn = CheckIn,
            LastCheckIn = CheckIn,
            NightCount = 7,
            AdultCount = 2,
            DepartureAirportCodes = [],
            Levels = [],
            Views = [],
            Types = [],
            RequiredFeatures = [],
            Resorts = [],
        };
    }



    private static FoundRoom Room()
    {
        return new FoundRoom
        {
            SearchItemId = Guid.Parse("ae15c6d7-e8f9-4a0b-9b2c-3d4e5f607182"),
            ResortId = Guid.Parse("bf26d7e8-f90a-4b1c-8c3d-4e5f60718293"),
            CheckIn = CheckIn,
            CheckOut = CheckIn.AddDays(7),
            RoomCategoryId = Guid.Parse("c037e8f9-0a1b-4c2d-9d4e-5f60718293a4"),
            RoomName = "Garden room",
        };
    }



    private static FoundFare Fare()
    {
        return new FoundFare
        {
            SearchItemId = Guid.Parse("ae15c6d7-e8f9-4a0b-9b2c-3d4e5f607182"),
            OriginAirportCode = "AAA",
            FareAmount = 700m,
            Outbound = [],
            Return = [],
        };
    }
}
