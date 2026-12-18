using System.Net.Http.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// <see cref="ISearchPreviewService"/> over HTTP. The call is signed in; the API's answers come back
/// as <see cref="ApiCallException"/>.
/// </summary>
public sealed class SearchPreviewClient : ISearchPreviewService
{
    private readonly ApiTransport _transport;



    internal SearchPreviewClient(ApiTransport transport)
    {
        _transport = transport;
    }



    /// <inheritdoc />
    [Operation("previewSearch")]
    public Task<SearchPreviewResponse> PreviewAsync(SearchDefinition definition, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(definition);

        return _transport.SendAsync
        (
            HttpMethod.Post,
            "searches/preview",
            () => JsonContent.Create(definition, ContractsJson.Default.SearchDefinition),
            version: null,
            ContractsJson.Default.SearchPreviewResponse,
            cancellationToken
        );
    }
}
