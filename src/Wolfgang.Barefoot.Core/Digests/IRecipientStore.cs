using Wolfgang.Barefoot.Contracts.Digests;

namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// The address books: the extra addresses each owner's searches may mail (ADR 0006 §2).
/// </summary>
public interface IRecipientStore
{
    /// <summary>
    /// Every recipient in one owner's address book, in the order of the addresses. Empty when the
    /// owner has none or is not known.
    /// </summary>
    /// <param name="ownerId">The owner.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<IReadOnlyList<RecipientResponse>> ListAsync(Guid ownerId, CancellationToken cancellationToken);



    /// <summary>
    /// How many recipients an owner's address book holds.
    /// </summary>
    /// <param name="ownerId">The owner.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<int> CountAsync(Guid ownerId, CancellationToken cancellationToken);



    /// <summary>
    /// Adds a recipient to an owner's address book.
    /// </summary>
    /// <param name="recipient">The recipient.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// The recipient as stored, or <see langword="null"/> when the owner already has the address:
    /// nothing is stored then.
    /// </returns>
    Task<RecipientResponse?> AddAsync(NewRecipient recipient, CancellationToken cancellationToken);
}
