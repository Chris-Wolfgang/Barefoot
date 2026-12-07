using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Searches;

/// <summary>
/// The error codes of a stored search (ADR 0012 §2): what is answered when it is not there, when its
/// name is taken, when it names a choice it cannot, when its owner cannot own it or is at the limit
/// of Active searches, or when its status does not allow a change. The rules of a
/// definition itself are <see cref="SearchErrors"/>.
/// </summary>
public static class StoredSearchErrors
{
    private const int Refused = 422;



    /// <summary>
    /// There is no search with the id, or the caller may not see it (ADR 0012 §2). Its argument is the id.
    /// </summary>
    public static readonly ErrorCode NotFound =
        new("search.not_found", 404, "There is no search {0}.");

    /// <summary>
    /// The owner already has a search with the name, once trimmed and with case ignored (ADR 0004 §5).
    /// Its argument is the name.
    /// </summary>
    public static readonly ErrorCode NameTaken =
        new("search.name_taken", 409, "You already have a search named '{0}'.", ErrorSeverity.Warning);

    /// <summary>
    /// The definition names a resort, airport, room value or recipient the search cannot name: one
    /// that does not exist, a room value of another kind than its list, or a recipient outside the
    /// owner's address book. Its arguments are the field and the id.
    /// </summary>
    public static readonly ErrorCode ChoiceUnknown =
        new("search.choice_unknown", Refused, "{0} names {1}, which cannot be chosen.", ErrorSeverity.Warning);

    /// <summary>
    /// The owner has not accepted the terms of use now in force, so no search can be made for them
    /// (ADR 0004 §8; ADR 0008 §5). Its argument is the owner's id.
    /// </summary>
    public static readonly ErrorCode OwnerCannotOwn =
        new("search.owner_cannot_own", Refused, "A search can be made for {0} once they have accepted the terms of use.", ErrorSeverity.Warning);

    /// <summary>
    /// The owner already has as many Active searches as <c>run.max_active_searches_per_user</c>
    /// allows (ADR 0012 §2). Its argument is the limit.
    /// </summary>
    public static readonly ErrorCode ActiveLimitReached =
        new("search.active_limit_reached", Refused, "An owner may have at most {0} active searches; deactivate one first.", ErrorSeverity.Warning);

    /// <summary>
    /// The search's status does not allow the change. Its arguments are the id, the status and the
    /// change asked for.
    /// </summary>
    public static readonly ErrorCode StatusConflict =
        new("search.status_conflict", 409, "Search {0} is {1}, so it cannot be {2}.", ErrorSeverity.Warning);

    /// <summary>
    /// The search is not a Draft, or it has run, so it is kept for its history. Its argument is the id.
    /// </summary>
    public static readonly ErrorCode NotDeletable =
        new("search.not_deletable", 409, "Search {0} cannot be deleted: only a Draft that has never run can be. Deactivate it instead.", ErrorSeverity.Warning);
}
