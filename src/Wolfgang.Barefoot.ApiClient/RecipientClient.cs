using System.Net.Http.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// <see cref="IRecipientService"/> over HTTP, on the routes of one user's address book. Every call is
/// signed in; a change names its version as <c>If-Match</c>, and the API's answers come back as
/// <see cref="ApiCallException"/>.
/// </summary>
/// <remarks>
/// <see cref="IRecipientService.ListAsync"/> names its owner, so it reads <c>listUserRecipients</c>,
/// which an Admin may call. The caller's own book, which needs no such right, is
/// <see cref="ListOwnAsync"/>: the client cannot tell that an owner is the caller.
/// </remarks>
public sealed class RecipientClient : IRecipientService
{
    private readonly ApiTransport _transport;



    internal RecipientClient(ApiTransport transport)
    {
        _transport = transport;
    }



    /// <summary>The caller's own address book.</summary>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>Every recipient in it.</returns>
    /// <exception cref="ApiCallException">The API answered with a status that is not a success.</exception>
    [Operation("listRecipients")]
    public Task<IReadOnlyList<RecipientResponse>> ListOwnAsync(CancellationToken cancellationToken)
    {
        return _transport.GetAsync("recipients", ContractsJson.Default.IReadOnlyListRecipientResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("listUserRecipients")]
    public Task<IReadOnlyList<RecipientResponse>> ListAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        return _transport.GetAsync(BookOf(ownerId), ContractsJson.Default.IReadOnlyListRecipientResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("createUserRecipient")]
    public Task<RecipientResponse> CreateAsync(Guid ownerId, RecipientRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return _transport.SendAsync(HttpMethod.Post, BookOf(ownerId), () => Body(request), version: null, ContractsJson.Default.RecipientResponse, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("updateUserRecipient")]
    public Task<RecipientResponse> UpdateAsync(Guid ownerId, Guid recipientId, long version, RecipientRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return _transport.SendAsync(HttpMethod.Put, PathOf(ownerId, recipientId), () => Body(request), version, ContractsJson.Default.RecipientResponse, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("deleteUserRecipient")]
    public Task DeleteAsync(Guid ownerId, Guid recipientId, long version, CancellationToken cancellationToken)
    {
        return _transport.SendAsync(HttpMethod.Delete, PathOf(ownerId, recipientId), body: null, version, cancellationToken);
    }



    private static string BookOf(Guid ownerId)
    {
        return "users/" + ownerId.ToString() + "/recipients";
    }



    private static string PathOf(Guid ownerId, Guid recipientId)
    {
        return BookOf(ownerId) + "/" + recipientId.ToString();
    }



    private static JsonContent Body(RecipientRequest request)
    {
        return JsonContent.Create(request, ContractsJson.Default.RecipientRequest);
    }
}
