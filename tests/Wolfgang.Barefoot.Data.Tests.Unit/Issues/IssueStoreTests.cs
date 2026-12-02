using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Data.Issues;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Issues;

/// <summary>
/// The issue store raises an issue once per person, kind and thing while it is open, and marks
/// issues as put right for everyone who has one (ADR 0008 §7). On SQLite.
/// </summary>
public sealed class IssueStoreTests
{
    private static readonly Guid Pat = Id(1);

    private static readonly Guid Kim = Id(2);

    private static readonly Guid Search = Id(10);

    private static readonly Guid OtherSearch = Id(11);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task RaiseAsync_when_the_person_has_no_such_issue_stores_it_as_new_and_open()
    {
        await using var database = await SeededAsync();
        await using (var context = database.NewContext())
        {
            Assert.True(await new IssueStore(context).RaiseAsync(Issue(), CancellationToken.None));
        }

        await using var read = database.NewContext();
        var stored = await read.OpenIssues.SingleAsync();

        Assert.NotEqual(Guid.Empty, stored.Id);
        Assert.Equal(Pat, stored.UserId);
        Assert.Equal(IssueKind.WindowPassed, stored.Kind);
        Assert.Equal("The check-in window of \"Winter week\" has passed.", stored.Subject);
        Assert.Equal("Set a new check-in window.", stored.ResolvesWhen);
        Assert.Equal(Search, stored.TargetId);
        Assert.Equal(Now, stored.RaisedUtc);
        Assert.Null(stored.AcknowledgedUtc);
        Assert.Null(stored.ResolvedUtc);
    }



    [Fact]
    public async Task RaiseAsync_when_the_same_issue_is_still_open_raises_no_second_one()
    {
        await using var database = await SeededAsync();
        await RaiseAsync(database, Issue());

        await using (var context = database.NewContext())
        {
            var again = Issue() with { Subject = "Again", RaisedUtc = Now.AddDays(1) };

            Assert.False(await new IssueStore(context).RaiseAsync(again, CancellationToken.None));
        }

        await using var read = database.NewContext();

        Assert.Equal(Now, (await read.OpenIssues.SingleAsync()).RaisedUtc);
    }



    [Fact]
    public async Task RaiseAsync_when_the_person_kind_or_thing_differs_raises_another()
    {
        await using var database = await SeededAsync();
        await RaiseAsync(database, Issue());

        await using (var context = database.NewContext())
        {
            var store = new IssueStore(context);

            Assert.True(await store.RaiseAsync(Issue() with { UserId = Kim }, CancellationToken.None));
            Assert.True(await store.RaiseAsync(Issue() with { Kind = IssueKind.DeliveryFailed }, CancellationToken.None));
            Assert.True(await store.RaiseAsync(Issue() with { TargetId = OtherSearch }, CancellationToken.None));
            Assert.True(await store.RaiseAsync(Issue() with { TargetId = null }, CancellationToken.None));
            Assert.False(await store.RaiseAsync(Issue() with { TargetId = null }, CancellationToken.None));
        }

        await using var read = database.NewContext();

        Assert.Equal(5, await read.OpenIssues.CountAsync());
    }



    [Fact]
    public async Task RaiseAsync_when_the_earlier_issue_was_resolved_raises_a_new_one()
    {
        await using var database = await SeededAsync();
        await RaiseAsync(database, Issue());

        await using (var context = database.NewContext())
        {
            var store = new IssueStore(context);
            await store.ResolveAsync(IssueKind.WindowPassed, Search, Now.AddHours(1), CancellationToken.None);

            Assert.True(await store.RaiseAsync(Issue() with { RaisedUtc = Now.AddDays(1) }, CancellationToken.None));
        }

        await using var read = database.NewContext();

        Assert.Equal(2, await read.OpenIssues.CountAsync());
    }



    [Fact]
    public async Task ResolveAsync_when_several_people_have_the_issue_resolves_it_for_each()
    {
        await using var database = await SeededAsync();
        await RaiseAsync(database, Issue());
        await RaiseAsync(database, Issue() with { UserId = Kim });
        await RaiseAsync(database, Issue() with { TargetId = OtherSearch });
        await RaiseAsync(database, Issue() with { Kind = IssueKind.DeliveryFailed });

        await using (var context = database.NewContext())
        {
            var resolved = await new IssueStore(context).ResolveAsync(IssueKind.WindowPassed, Search, Now.AddHours(1), CancellationToken.None);

            Assert.Equal(2, resolved);
        }

        await using var read = database.NewContext();
        var issues = await read.OpenIssues.ToListAsync();

        Assert.Equal(2, issues.Count(issue => issue.ResolvedUtc == Now.AddHours(1)));
        Assert.Equal(2, issues.Count(issue => issue.ResolvedUtc is null));
        Assert.All
        (
            issues.Where(issue => issue.ResolvedUtc is not null),
            issue =>
            {
                Assert.Equal(IssueKind.WindowPassed, issue.Kind);
                Assert.Equal(Search, issue.TargetId);
            }
        );
    }



    [Fact]
    public async Task ResolveAsync_when_an_issue_is_already_resolved_keeps_when_it_was()
    {
        await using var database = await SeededAsync();
        await RaiseAsync(database, Issue());

        await using (var context = database.NewContext())
        {
            var store = new IssueStore(context);

            Assert.Equal(1, await store.ResolveAsync(IssueKind.WindowPassed, Search, Now.AddHours(1), CancellationToken.None));
            Assert.Equal(0, await store.ResolveAsync(IssueKind.WindowPassed, Search, Now.AddHours(2), CancellationToken.None));
        }

        await using var read = database.NewContext();

        Assert.Equal(Now.AddHours(1), (await read.OpenIssues.SingleAsync()).ResolvedUtc);
    }



    [Fact]
    public async Task ResolveAsync_when_the_issue_is_about_no_single_thing_resolves_only_those()
    {
        await using var database = await SeededAsync();
        await RaiseAsync(database, Issue() with { Kind = IssueKind.AllDeliveriesFailed, TargetId = null });
        await RaiseAsync(database, Issue() with { Kind = IssueKind.AllDeliveriesFailed });

        await using var context = database.NewContext();

        var resolved = await new IssueStore(context).ResolveAsync(IssueKind.AllDeliveriesFailed, targetId: null, Now, CancellationToken.None);

        Assert.Equal(1, resolved);
    }



    [Fact]
    public async Task RaiseAsync_when_the_issue_is_null_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<ArgumentNullException>("issue", () => new IssueStore(context).RaiseAsync(null!, CancellationToken.None));
    }



    [Fact]
    public void Constructor_when_the_context_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("context", () => new IssueStore(null!));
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
