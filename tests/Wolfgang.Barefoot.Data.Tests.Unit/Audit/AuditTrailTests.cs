using Microsoft.EntityFrameworkCore;
using Wolfgang.AuditTrail;
using Wolfgang.AuditTrail.Entities;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Audit;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Audit;

/// <summary>
/// Every change to a configuration or reference entity names who made it; results and execution
/// tables are not audited (Barefoot#64). On SQLite, with the model's snake_case names.
/// </summary>
public sealed class AuditTrailTests
{
    private static readonly Guid AirportId = Guid.Parse("2b3c4d5e-6f70-4a81-9b92-a3b4c5d6e7f8");

    private static readonly DateTimeOffset Now = new(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);

    private static readonly SystemAuditUserProvider Job = new("bf-sample-job");



    [Fact]
    public async Task SaveChangesAsync_when_an_airport_is_added_writes_a_header_that_names_the_application()
    {
        await using var database = await TestDatabase.CreateAsync();
        await AddAirportAsync(database, Job);
        await using var context = database.NewContext();

        var header = await context.Set<AuditHeader>().SingleAsync();

        Assert.Equal("bf-sample-job", header.UserId);
        Assert.Null(header.OnBehalfOfUserId);
        Assert.Equal(AuditOperation.Insert, header.Operation);
        Assert.Equal("airport", header.EntityTable);
        Assert.Equal(typeof(Airport).FullName, header.EntityType);
        Assert.Equal(AirportId.ToString(), header.EntityKey, ignoreCase: true);
        Assert.Equal(Now.UtcDateTime, header.AuditedAtUtc);
        Assert.NotEqual(Guid.Empty, header.HeaderId);
        Assert.NotEqual(Guid.Empty, header.TransactionId);
    }



    [Fact]
    public async Task SaveChangesAsync_when_an_airport_is_added_writes_its_values_under_the_column_names()
    {
        await using var database = await TestDatabase.CreateAsync();
        await AddAirportAsync(database, Job);
        await using var context = database.NewContext();

        var details = await context.Set<AuditDetail>().ToDictionaryAsync(detail => detail.ColumnName, detail => detail.ValueText);

        Assert.Equal("AAA", details["code"]);
        Assert.Equal("Alpha Field", details["name"]);
        Assert.Equal("Alphaville", details["city"]);
        Assert.Equal("Exampleland", details["country"]);
        Assert.Equal("1", details["version"]);
        Assert.DoesNotContain("id", details.Keys);
    }



    [Fact]
    public async Task SaveChangesAsync_when_a_person_is_signed_in_records_the_person_beside_the_application()
    {
        await using var database = await TestDatabase.CreateAsync();
        await AddAirportAsync(database, new FixedUser(new AuditUser("bf-web", "5f6a7b8c-9d0e-4f1a-8b2c-3d4e5f6a7b8c")));
        await using var context = database.NewContext();

        var header = await context.Set<AuditHeader>().SingleAsync();

        Assert.Equal("bf-web", header.UserId);
        Assert.Equal("5f6a7b8c-9d0e-4f1a-8b2c-3d4e5f6a7b8c", header.OnBehalfOfUserId);
    }



    [Fact]
    public async Task SaveChangesAsync_when_an_airport_is_changed_writes_an_update_with_the_changed_values_only()
    {
        await using var database = await TestDatabase.CreateAsync();
        await AddAirportAsync(database, Job);

        await using (var audited = database.NewAuditedContext(new SystemAuditUserProvider("bf-other-job"), TestClock.At(Now.AddHours(1))))
        {
            var airport = await audited.Airports.SingleAsync();
            airport.Name = "Alpha International";
            await audited.SaveChangesAsync();
        }

        await using var context = database.NewContext();
        var header = await context.Set<AuditHeader>().SingleAsync(row => row.Operation == AuditOperation.Update);
        var details = await context
            .Set<AuditDetail>()
            .Where(detail => detail.HeaderId == header.HeaderId)
            .ToDictionaryAsync(detail => detail.ColumnName, detail => detail.ValueText);
        Assert.Equal("bf-other-job", header.UserId);
        Assert.Equal(Now.AddHours(1).UtcDateTime, header.AuditedAtUtc);
        Assert.Equal("airport", header.EntityTable);
        Assert.Equal(["name", "version"], details.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("Alpha International", details["name"]);
        Assert.Equal("2", details["version"]);
    }



    [Fact]
    public async Task SaveChangesAsync_when_a_not_audited_row_is_added_writes_no_header()
    {
        await using var database = await TestDatabase.CreateAsync();

        await using (var audited = database.NewAuditedContext(Job, TestClock.At(Now)))
        {
            audited.CatalogRefreshes.Add
            (
                new CatalogRefresh { Id = Guid.Parse("3c4d5e6f-7081-4b92-8ca3-b4c5d6e7f809"), Kind = CatalogKind.Airports, ReceivedUtc = Now }
            );
            await audited.SaveChangesAsync();
        }

        await using var context = database.NewContext();
        Assert.Single(await context.CatalogRefreshes.ToListAsync());
        Assert.Empty(await context.Set<AuditHeader>().ToListAsync());
    }



    [Fact]
    public async Task SaveChangesAsync_when_only_a_not_audited_column_changes_writes_no_header()
    {
        await using var database = await TestDatabase.CreateAsync();

        await using (var audited = database.NewAuditedContext(Job, TestClock.At(Now)))
        {
            var unassigned = await audited.AppUsers.SingleAsync(user => user.Oid == AppUser.UnassignedOid);
            unassigned.LastSeenUtc = Now;
            await audited.SaveChangesAsync();
        }

        await using var context = database.NewContext();
        Assert.Equal(Now, (await context.AppUsers.SingleAsync(user => user.Oid == AppUser.UnassignedOid)).LastSeenUtc);
        Assert.Empty(await context.Set<AuditHeader>().ToListAsync());
    }



    [Fact]
    public async Task SaveChangesAsync_when_the_change_fails_stores_no_audit_row_either()
    {
        await using var database = await TestDatabase.CreateAsync();
        await AddAirportAsync(database, Job);

        await using (var audited = database.NewAuditedContext(Job, TestClock.At(Now)))
        {
            audited.Airports.Add(NewAirport(Guid.Parse("4d5e6f70-8192-4ca3-9db4-c5d6e7f8091a"), "AAA"));

            await Assert.ThrowsAsync<DbUpdateException>(() => audited.SaveChangesAsync());
        }

        await using var context = database.NewContext();
        Assert.Single(await context.Airports.ToListAsync());
        Assert.Single(await context.Set<AuditHeader>().ToListAsync());
    }



    [Fact]
    public async Task SaveChangesAsync_when_two_rows_change_in_one_save_gives_their_headers_one_transaction_id()
    {
        await using var database = await TestDatabase.CreateAsync();

        await using (var audited = database.NewAuditedContext(Job, TestClock.At(Now)))
        {
            audited.Airports.Add(NewAirport(AirportId, "AAA"));
            audited.Airports.Add(NewAirport(Guid.Parse("4d5e6f70-8192-4ca3-9db4-c5d6e7f8091a"), "BBB"));
            await audited.SaveChangesAsync();
        }

        await using var context = database.NewContext();
        var headers = await context.Set<AuditHeader>().ToListAsync();
        Assert.Equal(2, headers.Count);
        Assert.Single(headers.Select(header => header.TransactionId).Distinct());
        Assert.Equal(2, headers.Select(header => header.HeaderId).Distinct().Count());
    }



    [Fact]
    public void UseAuditTrail_when_called_returns_the_builder_it_was_given()
    {
        var builder = new DbContextOptionsBuilder<BarefootDbContext>();

        Assert.Same(builder, builder.UseAuditTrail(Job, TestClock.Create()));
    }



    [Fact]
    public void UseAuditTrail_when_given_no_builder_throws()
    {
        var thrown = Assert.Throws<ArgumentNullException>
        (
            () => AuditTrailExtensions.UseAuditTrail<DbContextOptionsBuilder>(null!, Job, TestClock.Create())
        );

        Assert.Equal("optionsBuilder", thrown.ParamName);
    }



    [Fact]
    public void UseAuditTrail_when_given_no_user_provider_throws()
    {
        var thrown = Assert.Throws<ArgumentNullException>
        (
            () => new DbContextOptionsBuilder().UseAuditTrail(null!, TestClock.Create())
        );

        Assert.Equal("userProvider", thrown.ParamName);
    }



    [Fact]
    public void UseAuditTrail_when_given_no_clock_throws()
    {
        var thrown = Assert.Throws<ArgumentNullException>
        (
            () => new DbContextOptionsBuilder().UseAuditTrail(Job, null!)
        );

        Assert.Equal("clock", thrown.ParamName);
    }



    private static async Task AddAirportAsync(TestDatabase database, IAuditUserProvider userProvider)
    {
        await using var audited = database.NewAuditedContext(userProvider, TestClock.At(Now));

        audited.Airports.Add(NewAirport(AirportId, "AAA"));
        await audited.SaveChangesAsync();
    }



    private static Airport NewAirport(Guid id, string code)
    {
        return new Airport
        {
            Id = id,
            Code = code,
            Name = "Alpha Field",
            City = "Alphaville",
            Country = "Exampleland",
            FirstSeenUtc = Now,
        };
    }



    private sealed class FixedUser(AuditUser user) : IAuditUserProvider
    {
        public AuditUser GetCurrentUser()
        {
            return user;
        }
    }
}
