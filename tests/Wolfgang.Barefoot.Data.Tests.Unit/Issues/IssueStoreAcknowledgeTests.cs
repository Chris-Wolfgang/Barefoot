using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Data.Issues;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Issues;

/// <summary>
/// The issue store lists a person's unresolved issues of the kinds they may see, newest first, and
/// acknowledges them (ADR 0008 §7). On SQLite.
/// </summary>
public sealed class IssueStoreAcknowledgeTests
{
    private static readonly Guid Pat = Id(1);

    private static readonly Guid Kim = Id(2);

    private static readonly Guid Older = Id(20);

    private static readonly Guid Newer = Id(21);

    private static readonly Guid AdminOnly = Id(22);

    private static readonly Guid Resolved = Id(23);

    private static readonly Guid Kims = Id(24);

    private static readonly Guid Acknowledged = Id(25);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateTimeOffset Later = Now.AddHours(2);



    [Fact]
    public async Task ListOpenAsync_when_called_lists_only_the_persons_unresolved_issues_of_the_kinds_given_newest_first()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var open = await new IssueStore(context).ListOpenAsync(Pat, IssueKinds.Everyone, CancellationToken.None);

        Assert.Equal([Newer, Acknowledged, Older], open.Select(issue => issue.Id));
        Assert.Equal
        (
            new OpenIssueResponse(Older, IssueKind.WindowPassed, "Winter week's window passed.", "A new window is set.", Id(10), Now, null),
            open[2]
        );
    }



    [Fact]
    public async Task ListOpenAsync_when_the_Admin_only_kinds_are_given_lists_them_too()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var open = await new IssueStore(context).ListOpenAsync(Pat, IssueKinds.Admin, CancellationToken.None);

        Assert.Equal([AdminOnly, Newer, Acknowledged, Older], open.Select(issue => issue.Id));
    }



    [Fact]
    public async Task AcknowledgeAsync_when_the_issue_is_new_stores_the_time_and_gives_it_back()
    {
        await using var database = await SeededAsync();
        OpenIssueResponse? acknowledged;

        await using (var context = database.NewContext())
        {
            acknowledged = await new IssueStore(context).AcknowledgeAsync(Pat, Older, IssueKinds.Everyone, Later, CancellationToken.None);
        }

        await using var read = database.NewContext();
        Assert.Equal(Later, acknowledged!.AcknowledgedUtc);
        Assert.Equal(Later, (await read.OpenIssues.SingleAsync(issue => issue.Id == Older)).AcknowledgedUtc);
    }



    [Fact]
    public async Task AcknowledgeAsync_when_the_issue_is_already_acknowledged_keeps_the_first_time()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var acknowledged = await new IssueStore(context).AcknowledgeAsync(Pat, Acknowledged, IssueKinds.Everyone, Later, CancellationToken.None);

        Assert.Equal(Now.AddMinutes(30), acknowledged!.AcknowledgedUtc);
    }



    [Theory]
    [MemberData(nameof(NotVisible))]
    public async Task AcknowledgeAsync_when_the_issue_is_not_one_the_person_may_see_answers_nothing_and_changes_nothing(Guid issueId)
    {
        await using var database = await SeededAsync();

        await using (var context = database.NewContext())
        {
            Assert.Null(await new IssueStore(context).AcknowledgeAsync(Pat, issueId, IssueKinds.Everyone, Later, CancellationToken.None));
        }

        await using var read = database.NewContext();
        Assert.Null((await read.OpenIssues.SingleOrDefaultAsync(issue => issue.Id == issueId))?.AcknowledgedUtc);
    }



    public static TheoryData<Guid> NotVisible => [AdminOnly, Resolved, Kims, Id(99)];



    [Fact]
    public async Task AcknowledgeAllAsync_when_called_acknowledges_only_the_persons_new_visible_issues()
    {
        await using var database = await SeededAsync();
        int count;

        await using (var context = database.NewContext())
        {
            count = await new IssueStore(context).AcknowledgeAllAsync(Pat, IssueKinds.Everyone, Later, CancellationToken.None);
        }

        await using var read = database.NewContext();
        var acknowledged = await read.OpenIssues.ToDictionaryAsync(issue => issue.Id, issue => issue.AcknowledgedUtc);
        Assert.Equal(2, count);
        Assert.Equal(Later, acknowledged[Older]);
        Assert.Equal(Later, acknowledged[Newer]);
        Assert.Equal(Now.AddMinutes(30), acknowledged[Acknowledged]);
        Assert.Null(acknowledged[AdminOnly]);
        Assert.Null(acknowledged[Resolved]);
        Assert.Null(acknowledged[Kims]);
    }



    [Fact]
    public async Task ListOpenAsync_when_given_no_kinds_throws_and_so_do_the_acknowledgements()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new IssueStore(context);

        await Assert.ThrowsAsync<ArgumentNullException>("kinds", () => store.ListOpenAsync(Pat, null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("kinds", () => store.AcknowledgeAsync(Pat, Older, null!, Later, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("kinds", () => store.AcknowledgeAllAsync(Pat, null!, Later, CancellationToken.None));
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
        seed.OpenIssues.AddRange
        (
            Issue(Older, Pat, IssueKind.WindowPassed, Now),
            Issue(Newer, Pat, IssueKind.DeliveryFailed, Now.AddHours(1)),
            Issue(AdminOnly, Pat, IssueKind.AirportWithoutTimeZone, Now.AddHours(1).AddMinutes(1)),
            Issue(Resolved, Pat, IssueKind.ResortOffline, Now, resolvedUtc: Now.AddMinutes(5)),
            Issue(Kims, Kim, IssueKind.DeliveryFailed, Now),
            Issue(Acknowledged, Pat, IssueKind.ResortOffline, Now.AddMinutes(10), acknowledgedUtc: Now.AddMinutes(30))
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static OpenIssue Issue
    (
        Guid id,
        Guid userId,
        IssueKind kind,
        DateTimeOffset raisedUtc,
        DateTimeOffset? acknowledgedUtc = null,
        DateTimeOffset? resolvedUtc = null
    )
    {
        return new OpenIssue
        {
            Id = id,
            UserId = userId,
            Kind = kind,
            Subject = "Winter week's window passed.",
            ResolvesWhen = "A new window is set.",
            TargetId = Id(10),
            RaisedUtc = raisedUtc,
            AcknowledgedUtc = acknowledgedUtc,
            ResolvedUtc = resolvedUtc,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
