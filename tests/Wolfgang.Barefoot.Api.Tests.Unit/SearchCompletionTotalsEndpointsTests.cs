using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>POST /runs/{id}/searches/{searchId}/complete</c> stores the totals of the search's part of the
/// run once the search is completed, and none when the completion is refused (Barefoot#828).
/// </summary>
public sealed class SearchCompletionTotalsEndpointsTests
{
    private static readonly Guid RunId = Guid.Parse("75000000-0000-4000-8000-000000000011");

    private static readonly Guid SearchId = Guid.Parse("75000000-0000-4000-8000-000000000012");

    private static readonly Guid Owner = Guid.Parse("75000000-0000-4000-8000-000000000014");

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryDigestSource _source = new();

    private readonly InMemoryDigestStore _store = new();

    private readonly SearchCompletion _completion;

    private readonly SearchRunTotals _totals;



    public SearchCompletionTotalsEndpointsTests()
    {
        _completion = new SearchCompletion
        (
            _source,
            _store,
            new TestDigestLinks(),
            new DigestLayout("Example Trips", "for example resorts", MaxRoomsPerResort: 3),
            TestClock.At(Now),
            new InMemoryIssueStore()
        );
        _totals = new SearchRunTotals(_source, _store);
    }



    [Fact]
    public async Task CompleteAsync_when_the_search_is_completed_stores_its_totals_and_answers_the_outcome()
    {
        Hold(SearchRunStage.Downloaded);
        _source.HoldProgress(RunId, SearchId, new DigestProgress(2, 2, 0, 0));

        var result = await SearchCompletionEndpoints.CompleteAsync(RunId, SearchId, _completion, _totals, CancellationToken.None);

        Assert.Equal(new SearchRunResponse(SearchId, RunStatus.Complete), result.Value);
        Assert.Single(_store.Stored);
        Assert.Equal(new PartTotals(CheapestTotalAmount: null, ChangeAmount: null, SearchVersion: 5), _store.TotalsOf(RunId, SearchId));
    }



    [Fact]
    public async Task CompleteAsync_when_lookups_still_wait_stores_no_totals()
    {
        Hold(SearchRunStage.Downloaded);
        _source.HoldProgress(RunId, SearchId, new DigestProgress(1, 2, 0, 0) { WaitingCount = 1 });

        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => SearchCompletionEndpoints.CompleteAsync(RunId, SearchId, _completion, _totals, CancellationToken.None)
        );

        Assert.Same(RunErrors.SearchNotSettled, exception.Code);
        Assert.Null(_store.TotalsOf(RunId, SearchId));
    }



    [Fact]
    public async Task CompleteAsync_when_given_no_totals_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "totals",
            () => SearchCompletionEndpoints.CompleteAsync(RunId, SearchId, _completion, null!, CancellationToken.None)
        );
    }



    private void Hold(SearchRunStage stage)
    {
        _source.Hold
        (
            RunId,
            new DigestSearch
            {
                SearchId = SearchId,
                SearchVersion = 5,
                Name = "Winter week",
                OwnerId = Owner,
                OwnerAddress = "lee@example.com",
                ExtraAddresses = [],
                RunStartedUtc = Now,
                FirstCheckIn = new DateOnly(2027, 4, 1),
                LastCheckIn = new DateOnly(2027, 4, 29),
                NightCount = 7,
                AdultCount = 2,
                DepartureAirportCodes = [],
                Levels = [],
                Views = [],
                Types = [],
                RequiredFeatures = [],
                Resorts = [],
            }
        );
        _store.Hold(RunId, SearchId, stage);
    }
}
