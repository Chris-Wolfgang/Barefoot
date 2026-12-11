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



    /// <inheritdoc />
    public Task<RecipientWrite> ChangeAsync
    (
        Guid recipientId,
        long version,
        NewRecipient recipient,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(recipient);
        cancellationToken.ThrowIfCancellationRequested();

        var index = _recipients.FindIndex(held => held.Id == recipientId && held.OwnerId == recipient.OwnerId);

        if (index < 0)
        {
            return Task.FromResult(new RecipientWrite(RecipientWriteOutcome.NotFound));
        }

        if (_recipients[index].Version != version)
        {
            return Task.FromResult(new RecipientWrite(RecipientWriteOutcome.Stale));
        }

        if (_recipients.Exists(held => held.OwnerId == recipient.OwnerId && held.Id != recipientId && string.Equals(held.Address, recipient.Address, StringComparison.Ordinal)))
        {
            return Task.FromResult(new RecipientWrite(RecipientWriteOutcome.AddressTaken));
        }

        var changed = _recipients[index] with
        {
            Address = recipient.Address,
            DisplayName = recipient.DisplayName,
            Version = version + 1,
        };

        _recipients[index] = changed;

        return Task.FromResult(new RecipientWrite(RecipientWriteOutcome.Done, changed));
    }



    /// <inheritdoc />
    public Task<RecipientWriteOutcome> RemoveAsync
    (
        Guid ownerId,
        Guid recipientId,
        long version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var index = _recipients.FindIndex(held => held.Id == recipientId && held.OwnerId == ownerId);

        if (index < 0)
        {
            return Task.FromResult(RecipientWriteOutcome.NotFound);
        }

        if (_recipients[index].Version != version)
        {
            return Task.FromResult(RecipientWriteOutcome.Stale);
        }

        _recipients.RemoveAt(index);

        return Task.FromResult(RecipientWriteOutcome.Done);
    }
}
