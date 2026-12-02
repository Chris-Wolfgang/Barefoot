namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// One person a stored digest is addressed to (ADR 0006 §2).
/// </summary>
/// <param name="UserId">The user, when the address is a user's sign-in address; <see langword="null"/> for an extra recipient.</param>
/// <param name="Address">The e-mail address.</param>
public sealed record DigestAddress(Guid? UserId, string Address);
