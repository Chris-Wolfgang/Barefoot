using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// A digest's links name the run by the search's part of it, the id the Results screen takes, so a
/// link opens the page with the run already chosen (Barefoot#95).
/// </summary>
public sealed class DigestAssemblyLinksTests
{
    private static readonly Guid RunId = Guid.Parse("95100000-0000-4000-8000-000000000001");

    private static readonly Guid SearchRunId = Guid.Parse("95100000-0000-4000-8000-000000000002");

    private static readonly Guid SearchId = Guid.Parse("95100000-0000-4000-8000-000000000003");

    private static readonly Guid Bay = Guid.Parse("95100000-0000-4000-8000-000000000004");

    private static readonly TestDigestLinks Links = new();



    [Fact]
    public void Of_when_made_links_the_search_and_each_resort_by_the_searchs_part_of_the_run()
    {
        var digest = DigestAssembly.Of(Parts(), new DigestLayout("Example Trips", "for example resorts", MaxRoomsPerResort: 2), Links);

        Assert.Equal(Links.ForSearch(SearchRunId, SearchId), digest.ResultsUrl);
        Assert.Equal(Links.ForResort(SearchRunId, SearchId, Bay), Assert.Single(digest.Resorts).ResultsUrl);
    }



    private static DigestParts Parts()
    {
        var checkIn = new DateOnly(2027, 2, 15);

        return new DigestParts
        {
            RunId = RunId,
            Search = new DigestSearch
            {
                SearchId = SearchId,
                SearchRunId = SearchRunId,
                Name = "Winter week",
                OwnerId = Guid.Parse("95100000-0000-4000-8000-000000000005"),
                OwnerAddress = "lee@example.com",
                ExtraAddresses = [],
                RunStartedUtc = new DateTimeOffset(2026, 11, 4, 6, 0, 0, TimeSpan.Zero),
                FirstCheckIn = checkIn,
                LastCheckIn = checkIn.AddDays(28),
                NightCount = 7,
                AdultCount = 2,
                DepartureAirportCodes = [],
                Levels = [],
                Views = [],
                Types = [],
                RequiredFeatures = [],
                Resorts = [new DigestSearchResort(Bay, "RES", "Example Bay", ShortName: null, DriveMinutes: null, WasLookedUp: true)],
            },
            Found = new DigestFound([], []),
            Progress = new DigestProgress(14, 14, 0, 0),
            SearchedOn = new DateOnly(2026, 11, 4),
        };
    }
}
