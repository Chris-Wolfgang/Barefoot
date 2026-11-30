using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Wolfgang.AuditTrail;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Data.Conventions;

/// <summary>
/// Sets the <c>Version</c> of the rows a save is about to write (ADR 0004 §10). The context owns the
/// number: whatever a caller put in the property of a new or changed row is replaced.
/// </summary>
internal static class VersionStamp
{
    /// <summary>The name every versioned entity gives its concurrency token.</summary>
    internal const string PropertyName = nameof(AppUser.Version);

    /// <summary>
    /// The version a new row is stored with. A row that does not exist yet reports 0
    /// (ADR 0012 §3), so its first write has to change the tag.
    /// </summary>
    internal const long FirstVersion = 1;



    /// <summary>
    /// Gives every new row <see cref="FirstVersion"/> and every changed row the version it was read
    /// with plus one. Rows that are unchanged or being deleted, and rows of entities without a
    /// <c>Version</c>, are left alone.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A changed row counts up from the version it was read with, not from the property's current
    /// value, so saving again after a failed save writes the same number and not one higher.
    /// </para>
    /// <para>
    /// A row of which only columns marked <see cref="NotAuditedAttribute"/> changed keeps its version.
    /// Such a column is a mark like "last seen": writing it is not an edit, must not make someone
    /// else's edit of the row stale, and must not put a version change in the audit trail.
    /// </para>
    /// </remarks>
    /// <param name="changeTracker">The tracker of the context that is about to save.</param>
    public static void Apply(ChangeTracker changeTracker)
    {
        foreach (var entry in changeTracker.Entries())
        {
            if (entry.Metadata.FindProperty(PropertyName) is null)
            {
                continue;
            }

            var version = entry.Property(PropertyName);

            if (entry.State == EntityState.Added)
            {
                version.CurrentValue = FirstVersion;
            }
            else if (entry.State == EntityState.Modified)
            {
                var readWith = (long)version.OriginalValue!;

                if (IsEdited(entry))
                {
                    version.CurrentValue = readWith + 1;
                }
                else
                {
                    version.CurrentValue = readWith;
                    version.IsModified = false;
                }
            }
        }
    }



    /// <summary>
    /// Whether a changed row has a changed column that counts as an edit: one that is neither the
    /// version itself nor marked <see cref="NotAuditedAttribute"/>.
    /// </summary>
    private static bool IsEdited(EntityEntry entry)
    {
        return entry
            .Properties
            .Any(property => property.IsModified && IsEditable(property));
    }



    private static bool IsEditable(PropertyEntry property)
    {
        return !string.Equals(property.Metadata.Name, PropertyName, StringComparison.Ordinal)
            && property.Metadata.PropertyInfo?.IsDefined(typeof(NotAuditedAttribute), inherit: false) != true;
    }
}
