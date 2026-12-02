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
}
