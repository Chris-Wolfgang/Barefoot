using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Access;

/// <summary>
/// What a caller may be allowed to do (ADR 0005). Every endpoint declares one of these or says why
/// it needs none; <see cref="RolePermissions"/> says which roles hold which.
/// </summary>
public static class Permissions
{
    /// <summary>Read one's own searches, results, digests and price history.</summary>
    public static readonly Permission ReadOwn =
        new("own.read", "Read their own searches, results, digests and price history.");

    /// <summary>Create, edit, activate and deactivate one's own searches.</summary>
    public static readonly Permission EditOwnSearches =
        new("searches.edit_own", "Create, edit, activate and deactivate their own searches.");

    /// <summary>Execute runs: start, resume, claim, report, complete, abort and finish.</summary>
    public static readonly Permission ExecuteRuns =
        new("runs.execute", "Start, resume and finish runs, claim their work and report its results.");

    /// <summary>Write catalog snapshots of resorts and airports.</summary>
    public static readonly Permission WriteCatalogSnapshots =
        new("catalog.write_snapshots", "Write the snapshots of resorts and airports read from the booking site.");

    /// <summary>Send the pending digests of a run.</summary>
    public static readonly Permission SendDigests =
        new("digests.send", "Send the digests of a run that wait to be sent.");

    /// <summary>Read the status of every digest delivery.</summary>
    public static readonly Permission ReadDeliveries =
        new("deliveries.read", "Read the status of every digest delivery.");

    /// <summary>Read runs, their progress and why lookups failed.</summary>
    public static readonly Permission ReadRuns =
        new("runs.read", "Read runs, their progress and why lookups failed.");

    /// <summary>Read and change anyone's searches, results, digests and address book.</summary>
    public static readonly Permission ManageAnyUser =
        new("users.manage_data", "Read and change the searches, results, digests and address book of any user.");

    /// <summary>Change reference data: a resort's short name and drive time, an airport's time zone.</summary>
    public static readonly Permission ManageReferenceData =
        new("reference_data.manage", "Change the reference data the booking site does not give.");

    /// <summary>See the users and sign one out everywhere.</summary>
    public static readonly Permission ManageUsers =
        new("users.manage", "See the users and sign one out everywhere.");

    /// <summary>Read and change the settings.</summary>
    public static readonly Permission ManageSettings =
        new("settings.manage", "Read and change the settings.");

    /// <summary>Mark resolved by hand an Open issue that nothing resolves on its own (Barefoot#1028).</summary>
    public static readonly Permission ResolveIssues =
        new("issues.resolve", "Mark resolved by hand an Open issue that nothing resolves on its own.");



    /// <summary>Every permission.</summary>
    public static IReadOnlyList<Permission> All { get; } =
    [
        ReadOwn,
        EditOwnSearches,
        ExecuteRuns,
        WriteCatalogSnapshots,
        SendDigests,
        ReadDeliveries,
        ReadRuns,
        ManageAnyUser,
        ManageReferenceData,
        ManageUsers,
        ManageSettings,
        ResolveIssues,
    ];
}
