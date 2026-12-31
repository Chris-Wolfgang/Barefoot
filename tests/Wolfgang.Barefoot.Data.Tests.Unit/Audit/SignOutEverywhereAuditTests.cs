using Microsoft.EntityFrameworkCore;
using Wolfgang.AuditTrail;
using Wolfgang.AuditTrail.Entities;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Audit;
using Wolfgang.Barefoot.Data.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Audit;

/// <summary>
/// Signing a person out everywhere is audited: the audit trail says who did it, when, and what
/// changed (Barefoot#63, ADR 0005). On SQLite, with the provider the API uses.
/// </summary>
public sealed class SignOutEverywhereAuditTests
{
    private static readonly Guid Admin = Guid.Parse("1a2b3c4d-5e6f-4a70-8b91-c2d3e4f5a6b7");

    private static readonly Guid Kim = Guid.Parse("2b3c4d5e-6f70-4b81-9ca2-d3e4f5a6b7c8");

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);



    [Fact]
    public async Task EndSessionsAsync_when_an_admin_signs_a_person_out_writes_an_update_naming_the_admin_and_the_change()
    {
        await using var database = await TestDatabase.CreateAsync();

        await using (var seed = database.NewContext())
        {
            seed.AppUsers.Add(new AppUser { Oid = Kim, DisplayName = "Kim Example", Email = "kim@example.com", LastSeenUtc = Now });
            await seed.SaveChangesAsync();
        }

        var provider = new CallerAuditUserProvider("bf-api", new TestCaller { PersonId = Admin });
        await using (var audited = database.NewAuditedContext(provider, TestClock.At(Now.AddMinutes(5))))
        {
            Assert.NotNull(await new UserStore(audited).EndSessionsAsync(Kim, 1, Now.AddMinutes(5), CancellationToken.None));
        }

        await using var context = database.NewContext();
        var header = await context.Set<AuditHeader>().SingleAsync();
        var details = await context
            .Set<AuditDetail>()
            .Where(detail => detail.HeaderId == header.HeaderId)
            .ToDictionaryAsync(detail => detail.ColumnName, detail => detail.ValueText);

        Assert.Equal(AuditOperation.Update, header.Operation);
        Assert.Equal("app_user", header.EntityTable);
        Assert.Equal(Kim.ToString(), header.EntityKey, ignoreCase: true);
        Assert.Equal("bf-api", header.UserId);
        Assert.Equal(Admin.ToString(), header.OnBehalfOfUserId);
        Assert.Equal(Now.AddMinutes(5).UtcDateTime, header.AuditedAtUtc);
        Assert.Equal(["sessions_valid_after_utc", "version"], details.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("2026-11-04T06:45:00.0000000+00:00", details["sessions_valid_after_utc"]);
        Assert.Equal("2", details["version"]);
    }
}
