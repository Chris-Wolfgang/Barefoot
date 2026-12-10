using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// Lists the stored digests and where each delivery stands (DESIGN §9; ADR 0006 §5; Barefoot#107,
/// Barefoot#110): every delivery for an Admin, and "my digests" for a user. A digest belongs to the
/// owner of its search. The lists are paged and newest first unless the caller asks otherwise.
/// </summary>
public sealed class DigestList
{
    private readonly IDeliveryStore _store;

    private readonly ICaller _caller;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">The stored digests.</param>
    /// <param name="caller">Who the list is made for.</param>
    public DigestList(IDeliveryStore store, ICaller caller)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(caller);

        _store = store;
        _caller = caller;
    }



    /// <summary>
    /// One page of every digest the caller sees (<see cref="Visibility.Of"/>): every owner's for a
    /// caller whose roles grant <see cref="Permissions.ManageAnyUser"/>, otherwise their own.
    /// </summary>
    /// <param name="filter">What to narrow the list to.</param>
    /// <param name="page">Which page.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException"><see cref="PageErrors.Malformed"/>: the page asked for is not valid.</exception>
    public Task<Page<DigestDeliveryResponse>> ListAsync
    (
        DigestFilter filter,
        PageRequest page,
        CancellationToken cancellationToken
    )
    {
        return ListAsync(Visibility.Of(_caller.PersonId, _caller.Roles), filter, page, cancellationToken);
    }



    /// <summary>
    /// One page of the caller's own digests: those of the searches they own, whatever their roles.
    /// </summary>
    /// <param name="filter">What to narrow the list to.</param>
    /// <param name="page">Which page.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.NotSignedIn"/>: nobody is signed in, so nothing is anyone's own;
    /// <see cref="PageErrors.Malformed"/>: the page asked for is not valid.
    /// </exception>
    public Task<Page<DigestDeliveryResponse>> ListMineAsync
    (
        DigestFilter filter,
        PageRequest page,
        CancellationToken cancellationToken
    )
    {
        var person = _caller.PersonId
            ?? throw new ErrorCodeException(GeneralErrors.NotSignedIn);

        return ListAsync(Visibility.OnlyOf(person), filter, page, cancellationToken);
    }



    private Task<Page<DigestDeliveryResponse>> ListAsync
    (
        Visibility visibility,
        DigestFilter filter,
        PageRequest page,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(page);

        var query = DigestLists.TryResolve(page, out var resolved)
            ? resolved
            : throw new ErrorCodeException(PageErrors.Malformed);

        return _store.ListAsync(visibility, filter, query, cancellationToken);
    }
}
