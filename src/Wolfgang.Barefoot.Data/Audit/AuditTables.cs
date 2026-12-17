using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Wolfgang.AuditTrail;
using Wolfgang.AuditTrail.Entities;

namespace Wolfgang.Barefoot.Data.Audit;

/// <summary>
/// The two tables of <c>Wolfgang.AuditTrail</c> in Barefoot's model: what was changed, by whom and
/// when (<see cref="AuditHeader"/>), and each changed value (<see cref="AuditDetail"/>).
/// </summary>
/// <remarks>
/// The library owns the shape of its tables (ADR 0017 §7). They are created by <c>InitialCreate</c>
/// with every other table, and <see cref="Conventions.ModelConventions"/> does not hold them to the
/// two rules that shape cannot meet: a key that is one <see cref="Guid"/>, and no
/// <see cref="DateTime"/> column.
/// </remarks>
internal static class AuditTables
{
    /// <summary>The table of <see cref="AuditHeader"/>.</summary>
    public const string HeaderTableName = "audit_header";

    /// <summary>The table of <see cref="AuditDetail"/>.</summary>
    public const string DetailTableName = "audit_detail";



    /// <summary>The names of the tables the library owns.</summary>
    public static IReadOnlyList<string> Names { get; } = [HeaderTableName, DetailTableName];



    /// <summary>
    /// The library's options as Barefoot sets them: the two tables are in the default schema and
    /// have the names above. Whatever writes the audit trail is given the same options.
    /// </summary>
    public static AuditOptions NewOptions()
    {
        return new AuditOptions
        {
            HeaderTableName = HeaderTableName,
            DetailTableName = DetailTableName,
        };
    }



    /// <summary>
    /// Adds the two tables to the model as the library maps them. One thing is changed: deleting a
    /// header does not delete its details, because every foreign key of the model restricts its
    /// delete (docs/DATABASE-CONVENTIONS.md, Foreign keys).
    /// </summary>
    /// <param name="modelBuilder">The model being built.</param>
    public static void Configure(ModelBuilder modelBuilder)
    {
        // Stryker disable once Statement : ApplyAuditing refuses a missing builder with the same ArgumentNullException for 'modelBuilder', so removing the check changes nothing a test can see.
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyAuditing(NewOptions());

        modelBuilder
            .Entity<AuditDetail>()
            .HasOne(detail => detail.Header)
            .WithMany(header => header.Details)
            .HasForeignKey(detail => detail.HeaderId)
            .OnDelete(DeleteBehavior.Restrict);
    }



    /// <summary>Whether <paramref name="entity"/> is stored in one of the library's tables.</summary>
    /// <param name="entity">The entity.</param>
    public static bool Owns(IReadOnlyEntityType entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        return entity.GetTableName() is { } table && Names.Contains(table, StringComparer.Ordinal);
    }
}
