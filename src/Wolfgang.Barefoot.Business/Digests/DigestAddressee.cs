using System.Runtime.InteropServices;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// One address a digest is mailed to (<see cref="DigestRecipients"/>). Each addressee gets a
/// message of their own (ADR 0006).
/// </summary>
/// <param name="UserId">
/// The user the address is the sign-in address of, or <see langword="null"/> for an extra recipient
/// from the owner's address book.
/// </param>
/// <param name="Address">The e-mail address.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct DigestAddressee(Guid? UserId, string Address);
