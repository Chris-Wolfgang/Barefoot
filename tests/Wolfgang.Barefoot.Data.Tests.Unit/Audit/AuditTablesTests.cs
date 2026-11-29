using Microsoft.EntityFrameworkCore;
using Wolfgang.AuditTrail;
using Wolfgang.AuditTrail.Entities;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Audit;
using Wolfgang.Barefoot.Data.Conventions;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Audit;

public sealed class AuditTablesTests
{
    [Fact]
    public void Configure_when_the_builder_is_null_throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => AuditTables.Configure(null!));
    }



    [Fact]
    public void Owns_when_the_entity_is_null_throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => AuditTables.Owns(null!));
    }



    [Fact]
    public void NewOptions_when_called_names_the_two_tables_in_the_default_schema()
    {
        var options = AuditTables.NewOptions();

        Assert.Equal("audit_header", options.HeaderTableName);
        Assert.Equal("audit_detail", options.DetailTableName);
        Assert.Null(options.Schema);
    }



    [Fact]
    public async Task Names_when_read_are_the_names_the_model_gives_the_two_tables()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();

        Assert.Equal
        (
            AuditTables.Names,
            new[] { typeof(AuditHeader), typeof(AuditDetail) }.Select(type => context.Model.FindEntityType(type)!.GetTableName())
        );
    }



    [Fact]
    public async Task Owns_when_asked_of_every_table_of_the_model_owns_the_two_audit_tables_alone()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();

        Assert.Equal
        (
            [typeof(AuditDetail), typeof(AuditHeader)],
            context
                .Model
                .GetEntityTypes()
                .Where(AuditTables.Owns)
                .Select(entity => entity.ClrType)
                .OrderBy(type => type.Name, StringComparer.Ordinal)
        );
        Assert.False(AuditTables.Owns(context.Model.FindEntityType(typeof(Setting))!));
    }



    [Fact]
    public async Task Configure_when_applied_restricts_the_delete_of_a_header_that_has_details()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();

        var foreignKey = Assert.Single(context.Model.FindEntityType(typeof(AuditDetail))!.GetForeignKeys());

        Assert.Equal(typeof(AuditHeader), foreignKey.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior);
    }



    [Fact]
    public async Task Verify_when_given_the_model_of_BarefootDbContext_reports_nothing_of_the_audit_tables()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();
        var problems = ModelConventions.Verify(context.Model);

        Assert.DoesNotContain(problems, problem => problem.StartsWith("Audit", StringComparison.Ordinal));
    }



    [Fact]
    public async Task SaveChangesAsync_when_a_header_has_two_details_stores_them_and_numbers_the_details()
    {
        await using var database = await TestDatabase.CreateAsync();
        var headerId = Guid.NewGuid();

        await using (var context = database.NewContext())
        {
            context.Add
            (
                new AuditHeader
                {
                    HeaderId = headerId,
                    TransactionId = Guid.NewGuid(),
                    AuditedAtUtc = new DateTime(2026, 11, 28, 9, 30, 0, DateTimeKind.Utc),
                    UserId = "bf-maint",
                    EntityType = "Setting",
                    EntityTable = "setting",
                    EntityKey = "digest.send_hour",
                    Operation = AuditOperation.Update,
                    Details =
                    [
                        new AuditDetail { ColumnName = "value", ValueText = "7", ValueType = "String" },
                        new AuditDetail { ColumnName = "version", ValueText = "2", ValueType = "Int64" },
                    ],
                }
            );

            await context.SaveChangesAsync();
        }

        await using (var context = database.NewContext())
        {
            var header = await context
                .Set<AuditHeader>()
                .Include(found => found.Details)
                .SingleAsync();

            Assert.Equal(headerId, header.HeaderId);
            Assert.Equal(AuditOperation.Update, header.Operation);
            Assert.Equal
            (
                ["value", "version"],
                header
                    .Details
                    .OrderBy(detail => detail.DetailId)
                    .Select(detail => detail.ColumnName)
            );
            Assert.All(header.Details, detail => Assert.True(detail.DetailId > 0));
        }
    }
}
