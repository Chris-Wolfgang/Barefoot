using Wolfgang.Barefoot.Contracts.PriceHistory;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.PriceHistory;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Business.PriceHistory;

/// <summary>
/// Reads how a room's price has moved from run to run (DESIGN §12, Price history). The search is
/// read with what the caller sees (<see cref="Visibility.Of"/>); the prices come from the caller's
/// own searches, or from every owner's when an Admin asks for them.
/// </summary>
public sealed class PriceHistoryService : IPriceHistoryService
{
    private readonly IPriceHistoryStore _store;

    private readonly ICaller _caller;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">Reads the searches, rooms and prices.</param>
    /// <param name="caller">Who the work is done for.</param>
    public PriceHistoryService(IPriceHistoryStore store, ICaller caller)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(caller);

        _store = store;
        _caller = caller;
    }



    private Visibility Seen => Visibility.Of(_caller.PersonId, _caller.Roles);



    /// <inheritdoc />
    /// <remarks>
    /// Throws <see cref="ErrorCodeException"/> with <see cref="SearchStateErrors.NotFound"/> when the
    /// search is not seen, and <see cref="PriceHistoryErrors.ResortNotSearched"/> when the resort is
    /// not one of its resorts.
    /// </remarks>
    public async Task<PriceHistoryOptionsResponse> GetOptionsAsync
    (
        Guid searchId,
        Guid resortId,
        CancellationToken cancellationToken
    )
    {
        await SearchOfAsync(searchId, resortId, cancellationToken).ConfigureAwait(false);

        var rooms = await _store
            .ReadRoomsAsync(searchId, resortId, cancellationToken)
            .ConfigureAwait(false);

        return PriceHistoryOptions.Of
        (
            rooms
                .Select(room => new CapturedRoom(room.RoomCategoryId, room.Name, room.CheckIn))
                .ToList()
        );
    }



    /// <inheritdoc />
    /// <remarks>
    /// The stay, occupancy and cabin are the search's. A start date is a UTC date. Throws
    /// <see cref="ErrorCodeException"/> with <see cref="GeneralErrors.NotSignedIn"/> when nobody is
    /// signed in, <see cref="GeneralErrors.Forbidden"/> when someone who is not an Admin asks for
    /// every owner's captures, <see cref="GeneralErrors.Malformed"/> for a scope that is not known,
    /// and as <see cref="GetOptionsAsync"/> does for the search and resort.
    /// </remarks>
    public async Task<PriceHistoryResponse> GetAsync(PriceHistoryQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var ownerId = OwnerOf(query.Scope);
        var search = await SearchOfAsync(query.SearchId, query.ResortId, cancellationToken).ConfigureAwait(false);

        var lookup = new PriceLookup
        (
            query.ResortId,
            query.RoomCategoryId,
            query.CheckIn,
            query.CheckIn.AddDays(search.NightCount),
            search.AdultCount,
            search.ChildCount,
            search.InfantCount
        )
        {
            DepartureAirportId = query.DepartureAirportId,
            Cabin = search.Cabin,
            OwnerId = ownerId,
            FromUtc = query.From is { } from
                ? new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
                : null,
        };

        var prices = await _store
            .ReadPricesAsync(lookup, cancellationToken)
            .ConfigureAwait(false);

        var captures = PriceCaptures.Of
        (
            prices.Select(price => new CapturedPrice(price.CapturedUtc, price.RoomAmount, price.CheapestFareAmount))
        );

        return new PriceHistoryResponse
        (
            search.NightCount,
            search.AdultCount,
            search.ChildCount,
            search.InfantCount,
            PriceChanges.Of(captures, withAirfare: query.DepartureAirportId is not null)
        );
    }



    /// <summary>
    /// Whose searches the prices come from: the caller's own, or every owner's (<see langword="null"/>)
    /// for an Admin.
    /// </summary>
    /// <exception cref="ErrorCodeException">
    /// Nobody is signed in, someone who is not an Admin asks for every owner's captures, or the scope
    /// is not known.
    /// </exception>
    private Guid? OwnerOf(PriceHistoryScope scope)
    {
        var personId = _caller.PersonId ?? throw new ErrorCodeException(GeneralErrors.NotSignedIn);

        return scope switch
        {
            PriceHistoryScope.Mine => personId,
            PriceHistoryScope.AllUsers when RolePermissions.Grants(_caller.Roles, Permissions.ManageAnyUser) => null,
            PriceHistoryScope.AllUsers => throw new ErrorCodeException(GeneralErrors.Forbidden),
            _ => throw new ErrorCodeException(GeneralErrors.Malformed),
        };
    }



    private async Task<PriceHistorySearch> SearchOfAsync
    (
        Guid searchId,
        Guid resortId,
        CancellationToken cancellationToken
    )
    {
        var search = await _store
            .ReadSearchAsync(searchId, Seen, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ErrorCodeException(SearchStateErrors.NotFound, searchId);

        return search.ResortIds.Contains(resortId)
            ? search
            : throw new ErrorCodeException(PriceHistoryErrors.ResortNotSearched, searchId, resortId);
    }
}
