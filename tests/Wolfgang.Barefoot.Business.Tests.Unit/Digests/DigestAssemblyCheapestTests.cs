using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// The total a resort is compared with is chosen by the cheapest room of today: when that room has
/// no airfare, it is compared with a run before that had none either, even if a dearer room of
/// today came with flights.
/// </summary>
public sealed class DigestAssemblyCheapestTests
{
    private static readonly Guid North = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private static readonly Guid Flown = Guid.Parse("20000000-0000-4000-8000-000000000001");

    private static readonly Guid NotFlown = Guid.Parse("20000000-0000-4000-8000-000000000002");

    private static readonly DateOnly CheckIn = new(2027, 2, 15);



    [Fact]
    public void Of_when_the_cheapest_room_of_today_has_no_airfare_compares_it_with_a_run_before_without_any()
    {
        var parts = new DigestParts
        {
            RunId = Guid.Parse("60000000-0000-4000-8000-000000000001"),
            Search = Search(),
            Found = new DigestFound([Room(Flown, CheckIn, 4800m), Room(NotFlown, CheckIn.AddDays(1), 5000m)], [Fare(Flown, 1000m)]),
            Previous = new DigestFound([Room(NotFlown, CheckIn.AddDays(1), 5200m)], []),
            Progress = new DigestProgress(2, 2, 0, 0),
            SearchedOn = new DateOnly(2026, 11, 4),
        };

        var digest = DigestAssembly.Of(parts, new DigestLayout("Example Trips", "for example resorts", MaxRoomsPerResort: 2), new TestDigestLinks());

        var resort = Assert.Single(digest.Resorts);
        Assert.Equal(5000m, resort.FromAmount);
        Assert.Equal(-200m, resort.ChangeAmount);
    }



    private static DigestSearch Search()
    {
        return new DigestSearch
        {
            SearchId = Guid.Parse("40000000-0000-4000-8000-000000000001"),
            Name = "Winter week",
            OwnerId = Guid.Parse("40000000-0000-4000-8000-000000000002"),
            OwnerAddress = "lee@example.com",
            ExtraAddresses = [],
            RunStartedUtc = new DateTimeOffset(2026, 11, 4, 6, 0, 0, TimeSpan.Zero),
            FirstCheckIn = CheckIn,
            LastCheckIn = CheckIn.AddDays(28),
            NightCount = 7,
            AdultCount = 2,
            DepartureAirportCodes = [],
            Levels = [],
            Views = [],
            Types = [],
            RequiredFeatures = [],
            Resorts = [new DigestSearchResort(North, "RES", "North Bay", ShortName: null, DriveMinutes: null, WasLookedUp: true)],
        };
    }



    private static FoundRoom Room(Guid stay, DateOnly checkIn, decimal amount)
    {
        return new FoundRoom
        {
            SearchItemId = stay,
            ResortId = North,
            CheckIn = checkIn,
            CheckOut = checkIn.AddDays(7),
            RoomCategoryId = Guid.Parse("50000000-0000-4000-8000-000000000001"),
            RoomName = "Garden Villa",
            TotalAmount = amount,
        };
    }



    private static FoundFare Fare(Guid stay, decimal amount)
    {
        var leg = new FoundLeg
        (
            CheckIn,
            new TimeOnly(8, 0),
            "AAA",
            DepartureTimeZoneId: null,
            new TimeOnly(11, 0),
            "BBB",
            ArrivalTimeZoneId: null,
            IsOvernight: false
        );

        return new FoundFare
        {
            SearchItemId = stay,
            OriginAirportCode = "AAA",
            FareAmount = amount,
            Outbound = [leg],
            Return = [leg],
        };
    }
}
