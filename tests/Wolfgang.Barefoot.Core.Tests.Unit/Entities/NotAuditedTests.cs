using System.Reflection;
using Wolfgang.AuditTrail;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Entities;

/// <summary>
/// Which entities and columns stay out of the audit trail (DESIGN §8, <c>DATABASE-CONVENTIONS.md</c>
/// "Audit"). The lists are written out here, so a new entity is audited until someone decides it is not.
/// </summary>
public sealed class NotAuditedTests
{
    private static readonly Type[] Entities = typeof(Run)
        .Assembly
        .GetTypes()
        .Where(type => type is { IsClass: true, IsAbstract: false, Namespace: "Wolfgang.Barefoot.Core.Entities" })
        .ToArray();



    [Fact]
    public void NotAudited_when_read_from_the_entity_classes_marks_the_results_and_the_execution_tables_only()
    {
        var marked = Entities
            .Where(type => type.GetCustomAttribute<NotAuditedAttribute>() is not null)
            .Select(type => type.Name)
            .Order(StringComparer.Ordinal);

        Assert.Equal
        (
            [
                "CatalogRefresh",
                "DigestDelivery",
                "FlightDirection",
                "FlightLeg",
                "FlightOption",
                "FlightSet",
                "MatrixRun",
                "OpenIssue",
                "RoomResult",
                "RoomResultFeature",
                "Run",
                "SearchItem",
                "SearchItemFlightSet",
                "SearchRequest",
            ],
            marked
        );
    }



    [Fact]
    public void NotAudited_when_read_from_the_properties_marks_the_last_seen_instants_only()
    {
        var marked = Entities
            .SelectMany(type => type.GetProperties())
            .Where(property => property.GetCustomAttribute<NotAuditedAttribute>() is not null)
            .Select(property => $"{property.DeclaringType!.Name}.{property.Name}")
            .Order(StringComparer.Ordinal);

        Assert.Equal
        (
            [
                "AppUser.LastSeenUtc",
                "RoomCategory.LastSeenUtc",
                "VocabularyValue.LastSeenUtc",
            ],
            marked
        );
    }
}
