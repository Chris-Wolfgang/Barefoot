namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// Who a digest is mailed to (ADR 0006 §2; DESIGN §9): the owner's sign-in address, always, plus
/// the extras chosen for the search from the owner's address book. One message per addressee.
/// </summary>
public static class DigestRecipients
{
    /// <summary>
    /// The addressees of a search's digest: the owner first, then the extras in the order of their
    /// addresses, each address once.
    /// </summary>
    /// <param name="ownerId">The owner of the search.</param>
    /// <param name="ownerAddress">The owner's sign-in address.</param>
    /// <param name="extraAddresses">The addresses of the recipients the search mails besides its owner.</param>
    /// <exception cref="ArgumentException">The owner has no sign-in address.</exception>
    public static IReadOnlyList<DigestAddressee> Of
    (
        Guid ownerId,
        string ownerAddress,
        IEnumerable<string> extraAddresses
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerAddress);
        ArgumentNullException.ThrowIfNull(extraAddresses);

        var owner = ownerAddress.Trim();
        var extras = extraAddresses
            .Select(address => address.Trim())
            .Where(address => address.Length > 0 && !string.Equals(address, owner, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .Select(address => new DigestAddressee(UserId: null, address));

        return [new DigestAddressee(ownerId, owner), .. extras];
    }
}
