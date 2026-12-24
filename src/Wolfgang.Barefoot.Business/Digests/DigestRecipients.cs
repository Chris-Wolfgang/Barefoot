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

        return [new DigestAddressee(ownerId, owner), .. ExtrasOf(extraAddresses, owner)];
    }



    /// <summary>
    /// The addressees of a search's digest when its owner has no sign-in address (Barefoot#889): the
    /// extras alone, in the order of their addresses, each address once. The owner gets no delivery.
    /// </summary>
    /// <param name="extraAddresses">The addresses of the recipients the search mails besides its owner.</param>
    public static IReadOnlyList<DigestAddressee> WithoutOwner(IEnumerable<string> extraAddresses)
    {
        ArgumentNullException.ThrowIfNull(extraAddresses);

        return [.. ExtrasOf(extraAddresses, owner: null)];
    }



    /// <summary>
    /// The extras, trimmed, blank ones and the owner's own address (when there is one) left out, each address once.
    /// </summary>
    private static IEnumerable<DigestAddressee> ExtrasOf(IEnumerable<string> extraAddresses, string? owner)
    {
        return extraAddresses
            .Select(address => address.Trim())
            .Where(address => address.Length > 0 && !string.Equals(address, owner, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .Select(address => new DigestAddressee(UserId: null, address));
    }
}
