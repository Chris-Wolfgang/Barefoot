using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// An owner's address book (ADR 0006 §2; Barefoot#109): the extra addresses their searches may
/// mail. It reads the book and adds to it.
/// </summary>
public sealed class RecipientBook
{
    private readonly IRecipientStore _store;

    private readonly ISettings _settings;

    private readonly IUserStore _users;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">The address books.</param>
    /// <param name="settings">The settings.</param>
    /// <param name="users">The people who have signed in.</param>
    public RecipientBook
    (
        IRecipientStore store,
        ISettings settings,
        IUserStore users
    )
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(users);

        _store = store;
        _settings = settings;
        _users = users;
    }



    /// <summary>
    /// Every recipient in a user's address book, in the order of the addresses.
    /// </summary>
    /// <param name="ownerId">The user.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    public Task<IReadOnlyList<RecipientResponse>> ListAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        return _store.ListAsync(ownerId, cancellationToken);
    }



    /// <summary>
    /// Adds a recipient to a user's address book.
    /// </summary>
    /// <param name="ownerId">The user.</param>
    /// <param name="request">The address and its name.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// The entry is not valid (<see cref="RecipientEntry.Of"/>);
    /// <see cref="RecipientErrors.OwnAddress"/>: the address is the one the owner signs in with;
    /// <see cref="RecipientErrors.LimitReached"/>: the address book is full;
    /// <see cref="RecipientErrors.AddressTaken"/>: the owner already has the address.
    /// </exception>
    public async Task<RecipientResponse> CreateAsync
    (
        Guid ownerId,
        RecipientRequest request,
        CancellationToken cancellationToken
    )
    {
        var entry = RecipientEntry.Of(ownerId, request);

        var owner = await _users
            .FindAsync(ownerId, cancellationToken)
            .ConfigureAwait(false);

        if (owner is not null && string.Equals(owner.Email.Trim(), entry.Address, StringComparison.OrdinalIgnoreCase))
        {
            throw new ErrorCodeException(RecipientErrors.OwnAddress);
        }

        var most = await _settings
            .GetAsync(DigestSettings.MaxRecipientsPerOwner, cancellationToken)
            .ConfigureAwait(false);
        var held = await _store
            .CountAsync(ownerId, cancellationToken)
            .ConfigureAwait(false);

        if (held >= most)
        {
            throw new ErrorCodeException(RecipientErrors.LimitReached, most);
        }

        return await _store.AddAsync(entry, cancellationToken).ConfigureAwait(false)
            ?? throw new ErrorCodeException(RecipientErrors.AddressTaken, entry.Address);
    }
}
