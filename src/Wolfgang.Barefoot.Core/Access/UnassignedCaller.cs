using System.Collections.ObjectModel;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Core.Access;

/// <summary>
/// The caller of a local run before the application is connected to Entra (ADR 0004 §8;
/// Barefoot#129): the seeded "Unassigned" user, holding <see cref="AppRoles.Admin"/>. Until sign-in
/// works there is one developer and no real object id, so everything a local run creates is owned
/// by <see cref="AppUser.UnassignedOid"/>, and <c>bf-maint assign-owner</c> later moves it to that
/// developer.
/// </summary>
/// <remarks>
/// A host uses it only while it has no sign-in. Once Entra is connected, the caller comes from the
/// token and this type is not used.
/// </remarks>
public sealed class UnassignedCaller : ICaller
{
    private static readonly ReadOnlyCollection<string> AdminOnly = Array.AsReadOnly([AppRoles.Admin]);



    /// <summary>
    /// The seeded "Unassigned" user, <see cref="AppUser.UnassignedOid"/>.
    /// </summary>
    public Guid? PersonId => AppUser.UnassignedOid;



    /// <summary>
    /// <see cref="AppRoles.Admin"/>, and nothing else: the one developer may do everything.
    /// </summary>
    public IReadOnlyCollection<string> Roles => AdminOnly;
}
