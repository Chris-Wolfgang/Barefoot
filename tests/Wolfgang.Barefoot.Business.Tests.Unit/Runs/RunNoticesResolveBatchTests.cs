using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// A run start puts right the window and offline-resort issues of every search in one call to the
/// issue store for each kind, however many searches are active (Barefoot#939).
/// </summary>
public sealed class RunNoticesResolveBatchTests
{
    private static readonly Guid Pat = Id(1);

    private static readonly Guid Gateway = Id(20);

    private static readonly DateOnly Today = new(2027, 3, 1);

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 23, 30, 0, TimeSpan.Zero);

    private readonly InMemoryRunNoticeStore _store = new();

    private readonly InMemoryIssueStore _issues = new();



    [Fact]
    public async Task TellOwnersAsync_when_many_searches_run_resolves_with_two_store_calls()
    {
        var searches = Enumerable
            .Range(100, 25)
            .Select(number => Upcoming(Id(number), Id(number + 1000)))
            .ToArray();

        await TellAsync(searches);

        Assert.Equal(2, _issues.ResolveCallCount);
    }



    [Fact]
    public async Task TellOwnersAsync_when_several_searches_and_resorts_had_issues_puts_each_right()
    {
        var searches = Enumerable
            .Range(100, 3)
            .Select(number => Upcoming(Id(number), Id(number + 1000)))
            .ToArray();

        foreach (var search in searches)
        {
            await RaiseAsync(IssueKind.WindowPassed, search.SearchId);
            await RaiseAsync(IssueKind.ResortOffline, search.Resorts[0].ResortId);
        }

        await RaiseAsync(IssueKind.WindowPassed, Id(999));

        await TellAsync(searches);

        var open = Assert.Single(_issues.Open);
        Assert.Equal(Id(999), open.TargetId);
    }



    private Task TellAsync(ActiveSearch[] searches)
    {
        var plan = RunPlanner.Plan(searches, Today, minimumLeadDays: 4);

        return new RunNotices(_store, _issues).TellOwnersAsync(searches, plan, Now, CancellationToken.None);
    }



    private Task<bool> RaiseAsync(IssueKind kind, Guid targetId)
    {
        var issue = new NewIssue
        {
            UserId = Pat,
            Kind = kind,
            Subject = "Something is wrong.",
            ResolvesWhen = "Put it right.",
            TargetId = targetId,
            RaisedUtc = Now.AddDays(-1),
        };

        return _issues.RaiseAsync(issue, CancellationToken.None);
    }



    private static ActiveSearch Upcoming(Guid searchId, Guid resortId)
    {
        return new ActiveSearch
        {
            SearchId = searchId,
            Resorts = [new ActiveSearchResort(resortId, Gateway, IsOnline: true)],
            Window = new OneTimeWindow(Today.AddDays(9), Today.AddDays(9)),
            NightCount = 7,
            AdultCount = 2,
            RunOrder = 50,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
