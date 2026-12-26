using System.Net.Http.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Issues;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// <see cref="IIssueService"/> over HTTP. Every call is signed in, and the API's answers come back as
/// <see cref="ApiCallException"/>.
/// </summary>
/// <remarks>
/// An acknowledgement or a resolve by hand names no version, so the transport sends it again only when
/// it provably never reached the API.
/// </remarks>
public sealed class IssueClient : IIssueService
{
    private readonly ApiTransport _transport;



    internal IssueClient(ApiTransport transport)
    {
        _transport = transport;
    }



    /// <inheritdoc />
    [Operation("listIssues")]
    public Task<IReadOnlyList<OpenIssueResponse>> ListAsync(CancellationToken cancellationToken)
    {
        return _transport.GetAsync("issues", ContractsJson.Default.IReadOnlyListOpenIssueResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("acknowledgeIssue")]
    public Task<OpenIssueResponse> AcknowledgeAsync(Guid id, CancellationToken cancellationToken)
    {
        return _transport.SendAsync(HttpMethod.Post, "issues/" + id.ToString() + "/acknowledge", body: null, version: null, ContractsJson.Default.OpenIssueResponse, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("acknowledgeAllIssues")]
    public Task<IReadOnlyList<OpenIssueResponse>> AcknowledgeAllAsync(CancellationToken cancellationToken)
    {
        return _transport.SendAsync(HttpMethod.Post, "issues/acknowledge", body: null, version: null, ContractsJson.Default.IReadOnlyListOpenIssueResponse, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("resolveIssue")]
    public Task<IReadOnlyList<OpenIssueResponse>> ResolveAsync(Guid id, ResolveIssueRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return _transport.SendAsync(HttpMethod.Post, "issues/" + id.ToString() + "/resolve", () => JsonContent.Create(request, ContractsJson.Default.ResolveIssueRequest), version: null, ContractsJson.Default.IReadOnlyListOpenIssueResponse, cancellationToken);
    }
}
