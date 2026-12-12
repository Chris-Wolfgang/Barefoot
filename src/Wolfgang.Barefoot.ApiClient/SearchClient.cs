using System.Globalization;
using System.Net.Http.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// <see cref="ISearchService"/> over HTTP. Every call is signed in; a change names its version as
/// <c>If-Match</c>, and the API's answers come back as <see cref="ApiCallException"/>.
/// </summary>
public sealed class SearchClient : ISearchService
{
    private readonly ApiTransport _transport;



    internal SearchClient(ApiTransport transport)
    {
        _transport = transport;
    }



    /// <inheritdoc />
    [Operation("listSearches")]
    public Task<Page<SearchResponse>> ListAsync(SearchFilter filter, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(page);

        var path = Query.Of
        (
            "searches",
            [
                ("status", filter.Status?.ToString()),
                ("find", filter.Find),
                ("ownerId", filter.OwnerId?.ToString()),
                .. Query.PageOf(page),
            ]
        );

        return _transport.GetAsync(path, ContractsJson.Default.PageSearchResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("getSearch")]
    public Task<SearchResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        return _transport.GetAsync(PathOf(id), ContractsJson.Default.SearchResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    public Task<SearchResponse> CreateAsync(SearchDefinition definition, Guid? ownerId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(definition);

        return ownerId is { } owner
            ? CreateForAsync(owner, definition, cancellationToken)
            : CreateOwnAsync(definition, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("updateSearch")]
    public Task<SearchResponse> UpdateAsync(Guid id, long version, SearchDefinition definition, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(definition);

        return _transport.SendAsync(HttpMethod.Put, PathOf(id), Body(definition), version, ContractsJson.Default.SearchResponse, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("activateSearch")]
    public Task<SearchResponse> ActivateAsync(Guid id, long version, CancellationToken cancellationToken)
    {
        return _transport.SendAsync(HttpMethod.Post, PathOf(id) + "/activate", body: null, version, ContractsJson.Default.SearchResponse, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("deactivateSearch")]
    public Task<SearchResponse> DeactivateAsync(Guid id, long version, CancellationToken cancellationToken)
    {
        return _transport.SendAsync(HttpMethod.Post, PathOf(id) + "/deactivate", body: null, version, ContractsJson.Default.SearchResponse, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("deleteSearch")]
    public Task DeleteAsync(Guid id, long version, CancellationToken cancellationToken)
    {
        return _transport.SendAsync(HttpMethod.Delete, PathOf(id), version, cancellationToken);
    }



    /// <summary>A search of the caller's own: <c>POST /searches</c>.</summary>
    [Operation("createSearch")]
    private Task<SearchResponse> CreateOwnAsync(SearchDefinition definition, CancellationToken cancellationToken)
    {
        return _transport.SendAsync(HttpMethod.Post, "searches", Body(definition), version: null, ContractsJson.Default.SearchResponse, cancellationToken);
    }



    /// <summary>A search an Admin makes for someone else: <c>POST /users/{userId}/searches</c>.</summary>
    [Operation("createUserSearch")]
    private Task<SearchResponse> CreateForAsync(Guid ownerId, SearchDefinition definition, CancellationToken cancellationToken)
    {
        return _transport.SendAsync(HttpMethod.Post, "users/" + ownerId.ToString("D", CultureInfo.InvariantCulture) + "/searches", Body(definition), version: null, ContractsJson.Default.SearchResponse, cancellationToken);
    }



    private static string PathOf(Guid id)
    {
        return "searches/" + id.ToString("D", CultureInfo.InvariantCulture);
    }



    private static JsonContent Body(SearchDefinition definition)
    {
        return JsonContent.Create(definition, ContractsJson.Default.SearchDefinition);
    }
}
