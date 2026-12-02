using System.Net.Mail;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// What an address-book entry must look like before it is stored (ADR 0006 §2): an e-mail address
/// and a name, each within the length that is stored.
/// </summary>
public static class RecipientEntry
{
    /// <summary>The most characters of an address: the length of the column.</summary>
    public const int MaxAddressLength = 320;

    /// <summary>The most characters of a name: the length of the column.</summary>
    public const int MaxNameLength = 200;



    /// <summary>
    /// The entry as it is stored: the address trimmed and in lower case, so that an owner has an
    /// address once however it is typed, and the name trimmed.
    /// </summary>
    /// <param name="ownerId">The owner of the address book.</param>
    /// <param name="request">The address and the name as entered.</param>
    /// <exception cref="ErrorCodeException">
    /// The first thing wrong with the entry: <see cref="RecipientErrors.AddressRequired"/>,
    /// <see cref="RecipientErrors.AddressTooLong"/>, <see cref="RecipientErrors.AddressInvalid"/>,
    /// <see cref="RecipientErrors.NameRequired"/> or <see cref="RecipientErrors.NameTooLong"/>.
    /// </exception>
    public static NewRecipient Of(Guid ownerId, RecipientRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Address))
        {
            throw new ErrorCodeException(RecipientErrors.AddressRequired);
        }

        var address = request.Address.Trim();

        if (address.Length > MaxAddressLength)
        {
            throw new ErrorCodeException(RecipientErrors.AddressTooLong, MaxAddressLength);
        }

        if (!IsAddress(address))
        {
            throw new ErrorCodeException(RecipientErrors.AddressInvalid, address);
        }

        if (string.IsNullOrWhiteSpace(request.DisplayName))
        {
            throw new ErrorCodeException(RecipientErrors.NameRequired);
        }

        var name = request.DisplayName.Trim();

        if (name.Length > MaxNameLength)
        {
            throw new ErrorCodeException(RecipientErrors.NameTooLong, MaxNameLength);
        }

        return new NewRecipient(ownerId, address.ToLowerInvariant(), name);
    }



    /// <summary>
    /// Whether the text is one bare e-mail address: no display name, no spaces, and a domain with
    /// a dot in it.
    /// </summary>
    private static bool IsAddress(string text)
    {
        return !text.Any(char.IsWhiteSpace)
            && MailAddress.TryCreate(text, out var parsed)
            && string.Equals(parsed.Address, text, StringComparison.Ordinal)
            && parsed.Host.Contains('.', StringComparison.Ordinal)
            && !parsed.Host.StartsWith('.')
            && !parsed.Host.EndsWith('.');
    }
}
