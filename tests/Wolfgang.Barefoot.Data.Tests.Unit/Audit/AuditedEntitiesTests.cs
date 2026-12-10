using Wolfgang.AuditTrail;
using Wolfgang.Barefoot.Data.Audit;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Audit;

/// <summary>
/// Which entities of the model the audit trail records (DESIGN §8, <c>DATABASE-CONVENTIONS.md</c> "Audit",
/// Barefoot#64): the searches, settings, recipients, users and the reference line. <c>NotAuditedTests</c> in
/// the <c>Core</c> tests lists the results and execution tables that carry <see cref="NotAuditedAttribute"/>.
/// With both lists written out, an entity added to the model fails one of them until someone decides which
/// list it belongs on.
/// </summary>
public sealed class AuditedEntitiesTests
{
    [Fact]
    public async Task GetEntityTypes_when_the_NotAudited_entities_and_the_audit_tables_are_left_out_are_the_configuration_and_reference_entities()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();

        var audited = context
            .Model
            .GetEntityTypes()
            .Where(entity => !AuditTables.Owns(entity) && !entity.ClrType.IsDefined(typeof(NotAuditedAttribute), inherit: false))
            .Select(entity => entity.ClrType.Name)
            .Order(StringComparer.Ordinal);

        Assert.Equal
        (
            [
                "Airport",
                "AppUser",
                "Recipient",
                "Resort",
                "ResortSpan",
                "RoomCategory",
                "SearchDepartureAirport",
                "SearchMatrix",
                "SearchRecipient",
                "SearchResort",
                "SearchRoomFilter",
                "Setting",
                "VocabularyValue",
            ],
            audited
        );
    }
}
