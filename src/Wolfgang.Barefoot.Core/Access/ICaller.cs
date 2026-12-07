namespace Wolfgang.Barefoot.Core.Access;

/// <summary>
/// Who a unit of work is done for (ADR 0005): the signed-in person, when there is one. A host
/// that knows its caller implements it; it is read each time it is asked, so one instance serves
/// the whole of a request.
/// </summary>
public interface ICaller
{
    /// <summary>
    /// The object id of the signed-in person, or <see langword="null"/> when nobody is signed in:
    /// an unattended tool acting as itself.
    /// </summary>
    Guid? PersonId { get; }



    /// <summary>
    /// The app roles the caller holds, as the token's claims carry them (<see cref="AppRoles"/>);
    /// empty when they hold none. They decide what the caller may do and whose rows they see; the
    /// role stored on the user is for display only.
    /// </summary>
    IReadOnlyCollection<string> Roles { get; }
}
