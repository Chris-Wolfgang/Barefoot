namespace Wolfgang.Barefoot.Api.Tests.Integration;

/// <summary>A route that names one row by id.</summary>
/// <param name="Owned">The id of the other owner's row the route is asked about.</param>
/// <param name="Request">Asks the route about an id.</param>
internal sealed record OwnedRoute(Func<AnotherOwnersData, Guid> Owned, Func<Guid, AnotherOwnersData, HttpRequestMessage> Request);
