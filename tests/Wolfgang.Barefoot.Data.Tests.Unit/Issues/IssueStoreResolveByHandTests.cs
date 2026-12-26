using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Data.Issues;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Issues;

/// <summary>
/// The issue store resolves by hand every open issue of a kind about one thing, for every person who
/// has it, and keeps who resolved it and the note on each row (Barefoot#1028). On SQLite.
/// </summary>
public sealed class IssueStoreResolveByHandTests
{
    private static readonly Guid Alex = Id(1);

    private static readonly Guid Robin = Id(2);

    private static readonly Guid Run = Id(10);

    private static readonly Guid OtherRun = Id(11);

    private static readonly DateTimeOffset Raised = new(2026, 12, 20, 7, 15, 0, 123, TimeSpan.Zero);

    private static readonly DateTimeOffset Resolved = Raised.AddHours(3);



    [Fact]
    public async Task ResolveByHandAsync_when_every_Admin_has_the_issue_resolves_it_for_each_and_records_who_when_and_the_note()
    {
        await using var database = await SeededAsync();
        int resolved;

        await using (var context = database.NewContext())
        {
            var store = new IssueStore(context);
            await store.RaiseForAdminsAsync(Issue(Run), CancellationToken.None);
            resolved = await store.ResolveByHandAsync(IssueKind.NegativeFareStored, Run, Alex, "Checked the run.", Resolved, CancellationToken.None);
        }

        await using var read = database.NewContext();
        var stored = await read.OpenIssues.OrderBy(issue => issue.UserId).ToListAsync();
        Assert.Equal(2, resolved);
        Assert.Equal([Alex, Robin], stored.Select(issue => issue.UserId));
        Assert.All
        (
            stored,
            issue => Assert.Equal
            (
                ((DateTimeOffset?)Resolved, (Guid?)Alex, "Checked the run."),
                (issue.ResolvedUtc, issue.ResolvedByUserId, issue.ResolutionNote)
            )
        );
    }



    [Fact]
    public async Task ResolveByHandAsync_when_there_is_no_note_stores_none_and_the_issue_leaves_the_list()
    {
        await using var database = await SeededAsync();

        await using (var context = database.NewContext())
        {
            var store = new IssueStore(context);
            await store.RaiseForAdminsAsync(Issue(Run), CancellationToken.None);
            await store.ResolveByHandAsync(IssueKind.NegativeFareStored, Run, Robin, null, Resolved, CancellationToken.None);
        }

        await using var read = database.NewContext();
        Assert.All(await read.OpenIssues.ToListAsync(), issue => Assert.Null(issue.ResolutionNote));
        Assert.Empty(await new IssueStore(read).ListOpenAsync(Alex, IssueKinds.Admin, CancellationToken.None));
    }



    [Fact]
    public async Task ResolveByHandAsync_when_other_issues_are_open_or_already_resolved_leaves_them_as_they_are()
    {
        await using var database = await SeededAsync();

        await using (var context = database.NewContext())
        {
            var store = new IssueStore(context);
            await store.RaiseForAdminsAsync(Issue(Run), CancellationToken.None);
            await store.RaiseForAdminsAsync(Issue(OtherRun), CancellationToken.None);
            await store.RaiseAsync(Issue(Run) with { UserId = Alex, Kind = IssueKind.AirportWithoutTimeZone }, CancellationToken.None);
            await store.ResolveByHandAsync(IssueKind.NegativeFareStored, Run, Alex, "First.", Resolved, CancellationToken.None);
        }

        int again;

        await using (var context = database.NewContext())
        {
            again = await new IssueStore(context).ResolveByHandAsync(IssueKind.NegativeFareStored, Run, Robin, "Second.", Resolved.AddHours(1), CancellationToken.None);
        }

        await using var read = database.NewContext();
        var open = await read
            .OpenIssues
            .Where(issue => issue.ResolvedUtc == null)
            .Select(issue => new { issue.Kind, issue.TargetId, issue.ResolvedByUserId, issue.ResolutionNote })
            .ToListAsync();
        var first = await read
            .OpenIssues
            .Where(issue => issue.ResolvedUtc != null)
            .Select(issue => issue.ResolutionNote)
            .ToListAsync();
        Assert.Equal(0, again);
        Assert.Equal(3, open.Count);
        Assert.All(open, issue => Assert.Equal(((Guid?)null, (string?)null), (issue.ResolvedByUserId, issue.ResolutionNote)));
        Assert.Equal(["First.", "First."], first);
    }



    private static NewIssue Issue(Guid runId)
    {
        return NegativeFareIssue.Of(runId, "LS", 900m, 1000m, 1, Raised);
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.AddRange
        (
            new AppUser { Oid = Alex, DisplayName = "Alex", Email = "alex@example.com", Role = UserRole.Admin, LastSeenUtc = Raised },
            new AppUser { Oid = Robin, DisplayName = "Robin", Email = "robin@example.com", Role = UserRole.Admin, LastSeenUtc = Raised }
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
