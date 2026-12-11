using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// The error codes of the address books (ADR 0006 §2).
/// </summary>
public static class RecipientErrors
{
    private const int Refused = 422;



    /// <summary>The address is empty.</summary>
    public static readonly ErrorCode AddressRequired =
        new("recipient.address_required", Refused, "Give the recipient an e-mail address.", ErrorSeverity.Warning);

    /// <summary>The address is not an e-mail address. Its argument is what was given.</summary>
    public static readonly ErrorCode AddressInvalid =
        new("recipient.address_invalid", Refused, "'{0}' is not an e-mail address.", ErrorSeverity.Warning);

    /// <summary>The address is longer than is stored. Its argument is the most characters.</summary>
    public static readonly ErrorCode AddressTooLong =
        new("recipient.address_too_long", Refused, "An e-mail address is at most {0} characters.", ErrorSeverity.Warning);

    /// <summary>The name is empty.</summary>
    public static readonly ErrorCode NameRequired =
        new("recipient.name_required", Refused, "Give the recipient a name.", ErrorSeverity.Warning);

    /// <summary>The name is longer than is stored. Its argument is the most characters.</summary>
    public static readonly ErrorCode NameTooLong =
        new("recipient.name_too_long", Refused, "A name is at most {0} characters.", ErrorSeverity.Warning);

    /// <summary>The owner already has a recipient with the address (ADR 0006 §2). Its argument is the address.</summary>
    public static readonly ErrorCode AddressTaken =
        new("recipient.address_taken", 409, "You already have a recipient with the address {0}.", ErrorSeverity.Warning);

    /// <summary>The address is the one the owner signs in with (ADR 0006 §2); a digest already goes to it.</summary>
    public static readonly ErrorCode OwnAddress =
        new("recipient.own_address", Refused, "That is the address you sign in with. Your digests already go to it.", ErrorSeverity.Warning);

    /// <summary>The address book is full (ADR 0006 §2). Its argument is the most recipients it holds.</summary>
    public static readonly ErrorCode LimitReached =
        new("recipient.limit_reached", Refused, "An address book holds at most {0} recipients.", ErrorSeverity.Warning);

    /// <summary>The owner has no such recipient (ADR 0006 §2). Its argument is the recipient's id.</summary>
    public static readonly ErrorCode NotFound =
        new("recipient.not_found", 404, "There is no recipient {0} in this address book.");
}
