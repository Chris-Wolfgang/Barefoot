using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Data.Issues;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Issues;

/// <summary>
/// The issue store raises an Admin-only issue for every Admin who does not have it open, never for the
/// seeded "Unassigned" user or anyone else (DESIGN §12; Barefoot#116). On SQLite.
/// </summary>
public sealed class IssueStoreAdminTests
{
    private static readonly Guid Alex = Id(1);

    private static readonly Guid Robin = Id(2);

    private static readonly Guid Kim = Id(3);

    private static readonly DateTimeOffset Now = new(2026, 12, 4, 7, 15, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task RaiseForAdminsAsync_when_called_raises_the_issue_for_each_Admin_only()
    {
        await using var database = await SeededAsync();
        int raised;

        await using (var context = database.NewContext())
        {
            raised = await new IssueStore(context).RaiseForAdminsAsync(Issue(), CancellationToken.None);
        }

        await using var read = database.NewContext();
        var stored = await read.OpenIssues.OrderBy(issue => issue.UserId).ToListAsync();
        Assert.Equal(2, raised);
        Assert.Equal([Alex, Robin], stored.Select(issue => issue.UserId));
        Assert.All
        (
            stored,
            issue => Assert.Equal
            (
                (IssueKind.AllDeliveriesFailed, "Every digest failed.", "A digest is delivered.", (Guid?)null, Now, (DateTimeOffset?)null),
                (issue.Kind, issue.Subject, issue.ResolvesWhen, issue.TargetId, issue.RaisedUtc, issue.ResolvedUtc)
            )
        );
    }



    [Fact]
    public async Task RaiseForAdminsAsync_when_the_Unassigned_user_is_an_Admin_still_does_not_raise_it_for_them()
    {
        await using var database = await SeededAsync();

        await using (var promote = database.NewContext())
        {
            var unassigned = await promote.AppUsers.SingleAsync(user => user.Oid == AppUser.UnassignedOid);
            unassigned.Role = UserRole.Admin;
            await promote.SaveChangesAsync();
        }

        int raised;

        await using (var context = database.NewContext())
        {
            raised = await new IssueStore(context).RaiseForAdminsAsync(Issue(), CancellationToken.None);
        }

        await using var read = database.NewContext();
        var stored = await read.OpenIssues.OrderBy(issue => issue.UserId).ToListAsync();
        Assert.Equal(2, raised);
        Assert.Equal([Alex, Robin], stored.Select(issue => issue.UserId));
    }



    [Fact]
    public async Task RaiseForAdminsAsync_when_an_Admin_has_it_open_raises_it_only_for_the_others()
    {
        await using var database = await SeededAsync();

        await using (var context = database.NewContext())
        {
            await new IssueStore(context).RaiseAsync(Issue() with { UserId = Alex }, CancellationToken.None);
        }

        await using (var context = database.NewContext())
        {
            Assert.Equal(1, await new IssueStore(context).RaiseForAdminsAsync(Issue(), CancellationToken.None));
        }

        await using var read = database.NewContext();
        Assert.Equal(2, await read.OpenIssues.CountAsync());
    }



    [Fact]
    public async Task RaiseForAdminsAsync_when_the_last_one_was_resolved_raises_it_again()
    {
        await using var database = await SeededAsync();

        await using (var context = database.NewContext())
        {
            var store = new IssueStore(context);
            await store.RaiseForAdminsAsync(Issue(), CancellationToken.None);
            await store.ResolveAsync(IssueKind.AllDeliveriesFailed, null, Now.AddHours(1), CancellationToken.None);
        }

        await using (var context = database.NewContext())
        {
            Assert.Equal(2, await new IssueStore(context).RaiseForAdminsAsync(Issue(), CancellationToken.None));
        }
    }



    [Fact]
    public async Task RaiseForAdminsAsync_when_the_issue_is_missing_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<ArgumentNullException>("issue", () => new IssueStore(context).RaiseForAdminsAsync(null!, CancellationToken.None));
    }



    private static NewIssue Issue()
    {
        return new NewIssue
        {
            UserId = Guid.Empty,
            Kind = IssueKind.AllDeliveriesFailed,
            Subject = "Every digest failed.",
            ResolvesWhen = "A digest is delivered.",
            RaisedUtc = Now,
        };
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.AddRange
        (
            new AppUser { Oid = Alex, DisplayName = "Alex", Email = "alex@example.com", Role = UserRole.Admin, LastSeenUtc = Now },
            new AppUser { Oid = Robin, DisplayName = "Robin", Email = "robin@example.com", Role = UserRole.Admin, LastSeenUtc = Now },
            new AppUser { Oid = Kim, DisplayName = "Kim", Email = "kim@example.com", Role = UserRole.Editor, LastSeenUtc = Now }
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
