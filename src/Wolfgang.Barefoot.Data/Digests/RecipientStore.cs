using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Data.Digests;

/// <summary>
/// The address books, kept in the database (ADR 0006 §2).
/// </summary>
public sealed class RecipientStore : IRecipientStore
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes the store.
    /// </summary>
    /// <param name="context">The database.</param>
    public RecipientStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<RecipientResponse>> ListAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        // Serves: one owner's address book. Uses the unique index on recipient (owner_id, address),
        // which also gives the order.
        var recipients = await _context
            .Recipients
            .AsNoTracking()
            .Where(recipient => recipient.OwnerId == ownerId)
            .OrderBy(recipient => recipient.Address)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return recipients
            .Select(ResponseOf)
            .ToList();
    }



    /// <inheritdoc />
    public Task<int> CountAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        return _context
            .Recipients
            .CountAsync(recipient => recipient.OwnerId == ownerId, cancellationToken);
    }



    /// <inheritdoc />
    public async Task<RecipientResponse?> AddAsync(NewRecipient recipient, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipient);

        var isTaken = await _context
            .Recipients
            .AnyAsync(stored => stored.OwnerId == recipient.OwnerId && stored.Address == recipient.Address, cancellationToken)
            .ConfigureAwait(false);

        if (isTaken)
        {
            return null;
        }

        var added = Add(recipient);

        await _context
            .SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);

        return ResponseOf(added);
    }



    /// <summary>
    /// Puts a new recipient into the context; nothing is written until the context is saved.
    /// </summary>
    private Recipient Add(NewRecipient recipient)
    {
        var added = new Recipient
        {
            Id = Guid.NewGuid(),
            OwnerId = recipient.OwnerId,
            Address = recipient.Address,
            DisplayName = recipient.DisplayName,
        };

        _context.Recipients.Add(added);

        return added;
    }



    private static RecipientResponse ResponseOf(Recipient recipient)
    {
        return new RecipientResponse
        (
            recipient.Id,
            recipient.OwnerId,
            recipient.Address,
            recipient.DisplayName,
            recipient.Version
        );
    }
}
