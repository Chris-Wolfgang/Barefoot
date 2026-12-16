using System.Linq.Expressions;
using System.Runtime.InteropServices;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Core.Access;

/// <summary>
/// Whose rows a caller may see (ADR 0004 §4; Barefoot#60): the rows of one owner, or of every owner.
/// It is the one predicate every read of searches, results, digests and price history carries, so
/// that nothing a user sees reveals another user.
/// </summary>
/// <remarks>
/// The value nobody set sees nothing. A read that forgets to say whose rows it wants returns none,
/// and never everyone's.
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public readonly record struct Visibility
{
    private readonly bool _everyOwner;

    private readonly Guid? _ownerId;



    private Visibility(bool everyOwner, Guid? ownerId)
    {
        _everyOwner = everyOwner;
        _ownerId = ownerId;
    }



    /// <summary>Sees no row at all. It is what a value nobody set holds.</summary>
    public static Visibility Nothing => default;



    /// <summary>Sees the rows of every owner. Only an Admin reads with it.</summary>
    public static Visibility EveryOwner => new(everyOwner: true, ownerId: null);



    /// <summary>
    /// Sees the rows of one owner and of nobody else.
    /// </summary>
    /// <param name="ownerId">The owner: the object id of the user.</param>
    public static Visibility OnlyOf(Guid ownerId)
    {
        return new Visibility(everyOwner: false, ownerId);
    }



    /// <summary>
    /// What a caller sees: every owner's rows when their roles grant
    /// <see cref="Permissions.ManageAnyUser"/>, otherwise the rows of the signed-in person, and
    /// nothing when nobody is signed in.
    /// </summary>
    /// <param name="personId">The signed-in person, or <see langword="null"/> for nobody.</param>
    /// <param name="roles">The caller's roles, as the claims carry them.</param>
    public static Visibility Of(Guid? personId, IEnumerable<string> roles)
    {
        // Stryker disable once Statement : RolePermissions.Grants refuses missing roles with the same ArgumentNullException for 'roles', so removing the check changes nothing a test can see.
        ArgumentNullException.ThrowIfNull(roles);

        if (RolePermissions.Grants(roles, Permissions.ManageAnyUser))
        {
            return EveryOwner;
        }

        return personId is { } person
            ? OnlyOf(person)
            : Nothing;
    }



    /// <summary>
    /// Whether a row owned by <paramref name="ownerId"/> is seen.
    /// </summary>
    /// <param name="ownerId">The owner of the row.</param>
    public bool Sees(Guid ownerId)
    {
        return _everyOwner || _ownerId == ownerId;
    }



    /// <summary>
    /// The searches that are seen, as a predicate a query can carry to the database.
    /// </summary>
    public Expression<Func<SearchMatrix, bool>> Searches()
    {
        if (_everyOwner)
        {
            return _ => true;
        }

        if (_ownerId is not { } ownerId)
        {
            return _ => false;
        }

        return search => search.OwnerId == ownerId;
    }



    /// <summary>
    /// The recipients that are seen: the address book of the owner, as a predicate a query can carry
    /// to the database.
    /// </summary>
    public Expression<Func<Recipient, bool>> Recipients()
    {
        if (_everyOwner)
        {
            return _ => true;
        }

        if (_ownerId is not { } ownerId)
        {
            return _ => false;
        }

        return recipient => recipient.OwnerId == ownerId;
    }
}
