using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Data.Issues;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Issues;

/// <summary>
/// The issue store puts right the open issues of a kind about many things in one call, as one
/// call per thing would (Barefoot#939). On SQLite.
/// </summary>
public sealed class IssueStoreResolveEachTests
{
    private static readonly Guid Pat = Id(1);

    private static readonly Guid Kim = Id(2);

    private static readonly Guid Search = Id(10);

    private static readonly Guid OtherSearch = Id(11);

    private static readonly Guid ThirdSearch = Id(12);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task ResolveEachAsync_when_people_have_issues_about_the_things_resolves_only_those()
    {
        await using var database = await SeededAsync();
        await RaiseAsync(database, Issue());
        await RaiseAsync(database, Issue() with { UserId = Kim });
        await RaiseAsync(database, Issue() with { TargetId = OtherSearch });
        await RaiseAsync(database, Issue() with { TargetId = ThirdSearch });
        await RaiseAsync(database, Issue() with { Kind = IssueKind.ResortOffline });
        await RaiseAsync(database, Issue() with { TargetId = null });

        await using (var context = database.NewContext())
        {
            var resolved = await new IssueStore(context).ResolveEachAsync
            (
                IssueKind.WindowPassed,
                [Search, OtherSearch, Search],
                Now.AddHours(1),
                CancellationToken.None
            );

            Assert.Equal(3, resolved);
        }

        await using var read = database.NewContext();
        var issues = await read.OpenIssues.ToListAsync();

        Assert.Equal
        (
            new List<(Guid, Guid)> { (Pat, Search), (Pat, OtherSearch), (Kim, Search) },
            issues
                .Where(issue => issue.ResolvedUtc == Now.AddHours(1))
                .Select(issue => (issue.UserId, issue.TargetId!.Value))
                .Order()
                .ToList()
        );
        Assert.Equal(3, issues.Count(issue => issue.ResolvedUtc is null));
    }



    [Fact]
    public async Task ResolveEachAsync_when_an_issue_is_already_resolved_keeps_when_it_was()
    {
        await using var database = await SeededAsync();
        await RaiseAsync(database, Issue());

        await using (var context = database.NewContext())
        {
            var store = new IssueStore(context);

            Assert.Equal(1, await store.ResolveEachAsync(IssueKind.WindowPassed, [Search], Now.AddHours(1), CancellationToken.None));
            Assert.Equal(0, await store.ResolveEachAsync(IssueKind.WindowPassed, [Search], Now.AddHours(2), CancellationToken.None));
        }

        await using var read = database.NewContext();

        Assert.Equal(Now.AddHours(1), (await read.OpenIssues.SingleAsync()).ResolvedUtc);
    }



    [Fact]
    public async Task ResolveEachAsync_when_there_are_no_things_resolves_nothing()
    {
        await using var database = await SeededAsync();
        await RaiseAsync(database, Issue());

        await using (var context = database.NewContext())
        {
            Assert.Equal(0, await new IssueStore(context).ResolveEachAsync(IssueKind.WindowPassed, [], Now, CancellationToken.None));
        }

        await using var read = database.NewContext();

        Assert.Null((await read.OpenIssues.SingleAsync()).ResolvedUtc);
    }



    [Fact]
    public async Task ResolveEachAsync_when_the_things_are_null_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "targetIds",
            () => new IssueStore(context).ResolveEachAsync(IssueKind.WindowPassed, null!, Now, CancellationToken.None)
        );
    }



    [Fact]
    public async Task ResolveEachAsync_when_the_call_is_cancelled_throws_and_resolves_nothing()
    {
        await using var database = await SeededAsync();
        await RaiseAsync(database, Issue());

        await using (var context = database.NewContext())
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>
            (
                () => new IssueStore(context).ResolveEachAsync(IssueKind.WindowPassed, [Search], Now, new CancellationToken(canceled: true))
            );
        }

        await using var read = database.NewContext();

        Assert.Null((await read.OpenIssues.SingleAsync()).ResolvedUtc);
    }



    private static NewIssue Issue()
    {
        return new NewIssue
        {
            UserId = Pat,
            Kind = IssueKind.WindowPassed,
            Subject = "The check-in window of \"Winter week\" has passed.",
            ResolvesWhen = "Set a new check-in window.",
            TargetId = Search,
            RaisedUtc = Now,
        };
    }



    private static async Task RaiseAsync(TestDatabase database, NewIssue issue)
    {
        await using var context = database.NewContext();

        await new IssueStore(context).RaiseAsync(issue, CancellationToken.None);
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.AddRange
        (
            new AppUser { Oid = Pat, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now },
            new AppUser { Oid = Kim, DisplayName = "Kim Example", Email = "kim@example.com", LastSeenUtc = Now }
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
