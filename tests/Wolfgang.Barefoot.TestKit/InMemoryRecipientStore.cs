using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// Address books held in memory, for tests of the service that keeps them. Like the real store,
/// an owner has an address once.
/// </summary>
public sealed class InMemoryRecipientStore : IRecipientStore
{
    private readonly List<RecipientResponse> _recipients = [];



    /// <inheritdoc />
    public Task<IReadOnlyList<RecipientResponse>> ListAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<RecipientResponse> listed = _recipients
            .Where(recipient => recipient.OwnerId == ownerId)
            .OrderBy(recipient => recipient.Address, StringComparer.Ordinal)
            .ToList();

        return Task.FromResult(listed);
    }



    /// <inheritdoc />
    public Task<int> CountAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(_recipients.Count(recipient => recipient.OwnerId == ownerId));
    }



    /// <inheritdoc />
    public Task<RecipientResponse?> AddAsync(NewRecipient recipient, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipient);
        cancellationToken.ThrowIfCancellationRequested();

        if (_recipients.Exists(held => held.OwnerId == recipient.OwnerId && string.Equals(held.Address, recipient.Address, StringComparison.Ordinal)))
        {
            return Task.FromResult<RecipientResponse?>(null);
        }

        var added = new RecipientResponse
        (
            Guid.NewGuid(),
            recipient.OwnerId,
            recipient.Address,
            recipient.DisplayName,
            Version: 1
        );

        _recipients.Add(added);

        return Task.FromResult<RecipientResponse?>(added);
    }
}
