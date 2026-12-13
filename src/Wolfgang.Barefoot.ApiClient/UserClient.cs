using System.Net.Http.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// <see cref="IUserService"/> over HTTP. Every call is signed in; a change that names a version sends
/// it as <c>If-Match</c>, and the API's answers come back as <see cref="ApiCallException"/>.
/// </summary>
public sealed class UserClient : IUserService
{
    private readonly ApiTransport _transport;



    internal UserClient(ApiTransport transport)
    {
        _transport = transport;
    }



    /// <inheritdoc />
    [Operation("signInCurrentUser")]
    public Task<UserResponse> SignInAsync(CancellationToken cancellationToken)
    {
        return _transport.SendAsync(HttpMethod.Post, "users/me/sign-in", body: null, version: null, ContractsJson.Default.UserResponse, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("getCurrentUser")]
    public Task<UserResponse> GetCurrentAsync(CancellationToken cancellationToken)
    {
        return _transport.GetAsync("users/me", ContractsJson.Default.UserResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("acceptTerms")]
    public Task<UserResponse> AcceptDisclaimerAsync(AcceptDisclaimerRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return _transport.SendAsync
        (
            HttpMethod.Post,
            "users/me/terms",
            () => JsonContent.Create(request, ContractsJson.Default.AcceptDisclaimerRequest),
            version: null,
            ContractsJson.Default.UserResponse,
            cancellationToken
        );
    }



    /// <inheritdoc />
    [Operation("updateCurrentUserProfile")]
    public Task<UserResponse> UpdateProfileAsync(long version, UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return _transport.SendAsync
        (
            HttpMethod.Put,
            "users/me/profile",
            () => JsonContent.Create(request, ContractsJson.Default.UpdateProfileRequest),
            version,
            ContractsJson.Default.UserResponse,
            cancellationToken
        );
    }



    /// <inheritdoc />
    [Operation("listUsers")]
    public Task<Page<UserResponse>> ListAsync(UserFilter filter, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(page);

        var path = Query.Of
        (
            "users",
            [
                ("find", filter.Find),
                ("canOwnSearchOnly", filter.CanOwnSearchOnly ? "true" : null),
                .. Query.PageOf(page),
            ]
        );

        return _transport.GetAsync(path, ContractsJson.Default.PageUserResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("getUser")]
    public Task<UserResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        return _transport.GetAsync("users/" + id.ToString(), ContractsJson.Default.UserResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("signOutUserEverywhere")]
    public Task<UserResponse> SignOutEverywhereAsync(Guid id, long version, CancellationToken cancellationToken)
    {
        return _transport.SendAsync(HttpMethod.Post, "users/" + id.ToString() + "/sign-out-everywhere", body: null, version, ContractsJson.Default.UserResponse, cancellationToken);
    }
}
