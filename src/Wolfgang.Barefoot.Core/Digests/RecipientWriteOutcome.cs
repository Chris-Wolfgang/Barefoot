namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// What became of a change to, or the removal of, a recipient in an address book.
/// </summary>
public enum RecipientWriteOutcome
{
    /// <summary>The change was stored.</summary>
    Done = 0,

    /// <summary>The owner has no such recipient.</summary>
    NotFound = 1,

    /// <summary>The recipient is no longer at the version the caller named.</summary>
    Stale = 2,

    /// <summary>The owner already has another recipient with the address.</summary>
    AddressTaken = 3,
}
