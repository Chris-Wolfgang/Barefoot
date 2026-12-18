using System.Globalization;
using System.Net.Http.Json;
using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

/// <summary>
/// Every route an Editor may call, sorted by how it could show another owner's data (Barefoot#60): a
/// route that names a row by id, a list, or a route that only ever reads shared data or writes the
/// caller's own. Each key is the method and the route pattern of the endpoint, as the host maps it.
/// </summary>
internal static class OwnerScopedRoutes
{
    private const string Prefix = "/api/v0";

    private const string Version = "If-Match";

    private static readonly Guid RoomId = new("5e6f7a8b-9c0d-4e1f-8a2b-3c4d5e6f7a8b");



    /// <summary>
    /// The routes that name one row by id, each with the id of the other owner's row it is asked
    /// about and how to ask it about an id.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, OwnedRoute> ById = new Dictionary<string, OwnedRoute>(StringComparer.Ordinal)
    {
        ["GET /api/v0/searches/{id:guid}"] = new(data => data.Search.Id, (id, _) => Get($"/searches/{id}")),
        ["PUT /api/v0/searches/{id:guid}"] = new
        (
            data => data.Search.Id,
            (id, data) => Versioned(HttpMethod.Put, $"/searches/{id}", data, JsonContent.Create(Definition(), ContractsJson.Default.SearchDefinition))
        ),
        ["DELETE /api/v0/searches/{id:guid}"] = new(data => data.Search.Id, (id, data) => Versioned(HttpMethod.Delete, $"/searches/{id}", data)),
        ["POST /api/v0/searches/{id:guid}/activate"] = new(data => data.Search.Id, (id, data) => Versioned(HttpMethod.Post, $"/searches/{id}/activate", data)),
        ["POST /api/v0/searches/{id:guid}/deactivate"] = new(data => data.Search.Id, (id, data) => Versioned(HttpMethod.Post, $"/searches/{id}/deactivate", data)),
        ["GET /api/v0/searches/{searchId:guid}/runs"] = new(data => data.Search.Id, (id, _) => Get($"/searches/{id}/runs")),
        ["GET /api/v0/searches/{searchId:guid}/price-history/options"] = new(data => data.Search.Id, (id, _) => Get($"/searches/{id}/price-history/options?resortId={AnotherOwnersData.ResortId}")),
        ["GET /api/v0/searches/{searchId:guid}/price-history"] = new(data => data.Search.Id, (id, _) => Get($"/searches/{id}/price-history?resortId={AnotherOwnersData.ResortId}&roomCategoryId={RoomId}&checkIn=2027-01-10")),
        ["GET /api/v0/results/{searchRunId:guid}/summary"] = new(data => data.SearchRunId, (id, _) => Get($"/results/{id}/summary")),
        ["GET /api/v0/results/{searchRunId:guid}"] = new(data => data.SearchRunId, (id, _) => Get($"/results/{id}")),
        ["GET /api/v0/flight-sets/{flightSetId:guid}/options"] = new(data => data.FlightSetId, (id, _) => Get($"/flight-sets/{id}/options")),
        ["GET /api/v0/digests/{id:guid}"] = new(data => data.DigestId, (id, _) => Get($"/digests/{id}")),
        ["POST /api/v0/digests/{id:guid}/resend"] = new(data => data.DigestId, (id, _) => new HttpRequestMessage(HttpMethod.Post, Prefix + $"/digests/{id}/resend")),
        ["POST /api/v0/issues/{id:guid}/acknowledge"] = new(data => data.IssueId, (id, _) => new HttpRequestMessage(HttpMethod.Post, Prefix + $"/issues/{id}/acknowledge")),
    };

    /// <summary>The lists, each with the path that reads it.</summary>
    public static readonly IReadOnlyDictionary<string, string> Lists = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["GET /api/v0/searches"] = Prefix + "/searches",
        ["GET /api/v0/digests/mine"] = Prefix + "/digests/mine",
        ["GET /api/v0/issues"] = Prefix + "/issues",
        ["POST /api/v0/issues/acknowledge"] = Prefix + "/issues/acknowledge",
        ["GET /api/v0/recipients"] = Prefix + "/recipients",
        ["GET /api/v0/dashboard"] = Prefix + "/dashboard",
        ["GET /api/v0/dashboard/recent-results"] = Prefix + "/dashboard/recent-results",
        ["GET /api/v0/users/me"] = Prefix + "/users/me",
    };

    /// <summary>The routes that read only data every caller shares, or write only the caller's own, each with why.</summary>
    public static readonly IReadOnlyDictionary<string, string> Unowned = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["POST /api/v0/searches"] = "creates a search the caller owns",
        ["POST /api/v0/searches/preview"] = "reads only the definition sent and data every caller shares",
        ["GET /api/v0/catalog/status"] = "the catalog every caller shares",
        ["GET /api/v0/airports"] = "reference data every caller shares",
        ["GET /api/v0/resorts"] = "reference data every caller shares",
        ["GET /api/v0/vocabulary"] = "reference data every caller shares",
        ["POST /api/v0/users/me/sign-in"] = "records the caller's own sign-in",
        ["POST /api/v0/users/me/terms"] = "records the caller's own acceptance",
        ["PUT /api/v0/users/me/profile"] = "changes the caller's own profile",
    };



    private static HttpRequestMessage Get(string path)
    {
        return new HttpRequestMessage(HttpMethod.Get, Prefix + path);
    }



    private static HttpRequestMessage Versioned(HttpMethod method, string path, AnotherOwnersData data, HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, Prefix + path) { Content = content };
        request.Headers.TryAddWithoutValidation(Version, $"\"{data.Search.Version.ToString(CultureInfo.InvariantCulture)}\"");

        return request;
    }



    private static Contracts.Searches.SearchDefinition Definition()
    {
        return new Contracts.Searches.SearchDefinition
        {
            Name = "Spring",
            Brand = Contracts.Searches.Brand.Sandals,
            ResortIds = [AnotherOwnersData.ResortId],
            NightCount = 7,
            AdultCount = 2,
            WindowKind = Contracts.Searches.WindowKind.OneTime,
            FirstCheckIn = new DateOnly(2027, 2, 10),
            LastCheckIn = new DateOnly(2027, 2, 20),
        };
    }
}
