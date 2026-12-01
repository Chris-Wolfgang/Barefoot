namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// A recipient to add to an owner's address book (ADR 0006 §2).
/// </summary>
/// <param name="OwnerId">The owner of the address book.</param>
/// <param name="Address">The e-mail address, as it is to be stored.</param>
/// <param name="DisplayName">The name the owner knows the recipient by.</param>
public sealed record NewRecipient(Guid OwnerId, string Address, string DisplayName);
