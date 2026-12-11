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

        // Stryker disable once Block : without this check the unique index refuses the same add and the catch below answers it the same way; the check only spares a failed save.
        if (await IsTakenAsync(recipient, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        var added = Add(recipient);

        try
        {
            await _context
                .SaveAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // Two adds of the same address can both pass the check above; the unique index then
            // refuses the second. That one is answered as taken, like any other; any other failure
            // is not this and goes on.
            _context.ChangeTracker.Clear();

            if (!await IsTakenAsync(recipient, cancellationToken).ConfigureAwait(false))
            {
                throw;
            }

            return null;
        }

        return ResponseOf(added);
    }



    /// <inheritdoc />
    public async Task<RecipientWrite> ChangeAsync
    (
        Guid recipientId,
        long version,
        NewRecipient recipient,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(recipient);

        var stored = await FindAsync(recipient.OwnerId, recipientId, cancellationToken).ConfigureAwait(false);

        if (stored is null)
        {
            return new RecipientWrite(RecipientWriteOutcome.NotFound);
        }

        if (stored.Version != version)
        {
            return new RecipientWrite(RecipientWriteOutcome.Stale);
        }

        // Stryker disable once Block : without this check the unique index refuses the same change and the catch below answers it the same way; the check only spares a failed save.
        if (await IsTakenByAnotherAsync(recipient, recipientId, cancellationToken).ConfigureAwait(false))
        {
            return new RecipientWrite(RecipientWriteOutcome.AddressTaken);
        }

        stored.Address = recipient.Address;
        stored.DisplayName = recipient.DisplayName;

        try
        {
            await _context
                .SaveAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else changed or removed the recipient between this read and this save.
            _context.ChangeTracker.Clear();

            return new RecipientWrite(RecipientWriteOutcome.Stale);
        }
        catch (DbUpdateException)
        {
            // Another recipient can take the address between the check above and the save; the
            // unique index then refuses this one. Any other failure is not this and goes on.
            _context.ChangeTracker.Clear();

            if (!await IsTakenByAnotherAsync(recipient, recipientId, cancellationToken).ConfigureAwait(false))
            {
                throw;
            }

            return new RecipientWrite(RecipientWriteOutcome.AddressTaken);
        }

        return new RecipientWrite(RecipientWriteOutcome.Done, ResponseOf(stored));
    }



    /// <inheritdoc />
    public async Task<RecipientWriteOutcome> RemoveAsync
    (
        Guid ownerId,
        Guid recipientId,
        long version,
        CancellationToken cancellationToken
    )
    {
        var stored = await FindAsync(ownerId, recipientId, cancellationToken).ConfigureAwait(false);

        if (stored is null)
        {
            return RecipientWriteOutcome.NotFound;
        }

        if (stored.Version != version)
        {
            return RecipientWriteOutcome.Stale;
        }

        var links = await _context
            .SearchRecipients
            .Where(link => link.RecipientId == recipientId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        _context.SearchRecipients.RemoveRange(links);
        _context.Recipients.Remove(stored);

        try
        {
            await _context
                .SaveAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else changed or removed the recipient between this read and this delete.
            _context.ChangeTracker.Clear();

            return RecipientWriteOutcome.Stale;
        }

        return RecipientWriteOutcome.Done;
    }



    private Task<Recipient?> FindAsync(Guid ownerId, Guid recipientId, CancellationToken cancellationToken)
    {
        return _context
            .Recipients
            .SingleOrDefaultAsync(stored => stored.Id == recipientId && stored.OwnerId == ownerId, cancellationToken);
    }



    private Task<bool> IsTakenByAnotherAsync(NewRecipient recipient, Guid recipientId, CancellationToken cancellationToken)
    {
        return _context
            .Recipients
            .AnyAsync(stored => stored.OwnerId == recipient.OwnerId && stored.Address == recipient.Address && stored.Id != recipientId, cancellationToken);
    }



    private Task<bool> IsTakenAsync(NewRecipient recipient, CancellationToken cancellationToken)
    {
        return _context
            .Recipients
            .AnyAsync(stored => stored.OwnerId == recipient.OwnerId && stored.Address == recipient.Address, cancellationToken);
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
