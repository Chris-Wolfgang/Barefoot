using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Business.Users;

/// <summary>
/// The people who have signed in, for the caller (ADR 0004 §8, ADR 0005): a person's own row comes
/// from who is signed in; the list, another person's row and Sign out everywhere need
/// <see cref="Permissions.ManageUsers"/>. The work is done by <see cref="UserAccounts"/>.
/// </summary>
public sealed class UserService : IUserService
{
    private readonly UserAccounts _accounts;

    private readonly ICaller _caller;

    private readonly ICallerIdentity _identity;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="accounts">Reads and changes the people's rows.</param>
    /// <param name="caller">Who the work is done for.</param>
    /// <param name="identity">The name and address the caller's sign-in carries.</param>
    public UserService
    (
        UserAccounts accounts,
        ICaller caller,
        ICallerIdentity identity
    )
    {
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(identity);

        _accounts = accounts;
        _caller = caller;
        _identity = identity;
    }



    /// <inheritdoc />
    /// <remarks>
    /// The role stored is the highest person role the caller holds. A name the sign-in does not
    /// carry is taken from the address, and failing that is the id.
    /// </remarks>
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.NotSignedIn"/>: nobody is signed in; <see cref="GeneralErrors.Forbidden"/>:
    /// the caller holds no person role (Admin, Editor or Viewer), as a service principal does.
    /// </exception>
    public Task<UserResponse> SignInAsync(CancellationToken cancellationToken)
    {
        var oid = SignedIn;
        var role = RoleOf(_caller.Roles) ?? throw new ErrorCodeException(GeneralErrors.Forbidden);
        var email = _identity.Email ?? string.Empty;
        var name = NameOf(_identity.DisplayName, email, oid);

        return _accounts.SignInAsync(new SignIn(oid, name, email, role), cancellationToken);
    }



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.NotSignedIn"/>: nobody is signed in; <see cref="UserErrors.NotFound"/>:
    /// the caller has not signed in through <see cref="SignInAsync"/> yet.
    /// </exception>
    public Task<UserResponse> GetCurrentAsync(CancellationToken cancellationToken)
    {
        return _accounts.GetAsync(SignedIn, cancellationToken);
    }



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.NotSignedIn"/>: nobody is signed in; otherwise what
    /// <see cref="UserAccounts.AcceptDisclaimerAsync"/> refuses.
    /// </exception>
    public Task<UserResponse> AcceptDisclaimerAsync(AcceptDisclaimerRequest request, CancellationToken cancellationToken)
    {
        return _accounts.AcceptDisclaimerAsync(SignedIn, request, cancellationToken);
    }



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.NotSignedIn"/>: nobody is signed in; otherwise what
    /// <see cref="UserAccounts.UpdateProfileAsync"/> refuses.
    /// </exception>
    public Task<UserResponse> UpdateProfileAsync
    (
        long version,
        UpdateProfileRequest request,
        CancellationToken cancellationToken
    )
    {
        return _accounts.UpdateProfileAsync(SignedIn, version, request, cancellationToken);
    }



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.Forbidden"/>: the caller may not manage users; otherwise what
    /// <see cref="UserAccounts.ListAsync"/> refuses.
    /// </exception>
    public Task<Page<UserResponse>> ListAsync
    (
        UserFilter filter,
        PageRequest page,
        CancellationToken cancellationToken
    )
    {
        RequireManager();

        return _accounts.ListAsync(filter, page, cancellationToken);
    }



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.Forbidden"/>: the caller may not manage users;
    /// <see cref="UserErrors.NotFound"/>: nobody with that id has signed in.
    /// </exception>
    public Task<UserResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireManager();

        return _accounts.GetAsync(id, cancellationToken);
    }



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.Forbidden"/>: the caller may not manage users; otherwise what
    /// <see cref="UserAccounts.SignOutEverywhereAsync"/> refuses.
    /// </exception>
    public Task<UserResponse> SignOutEverywhereAsync
    (
        Guid id,
        long version,
        CancellationToken cancellationToken
    )
    {
        RequireManager();

        return _accounts.SignOutEverywhereAsync(id, version, cancellationToken);
    }



    private Guid SignedIn => _caller.PersonId ?? throw new ErrorCodeException(GeneralErrors.NotSignedIn);



    private void RequireManager()
    {
        if (!RolePermissions.Grants(_caller.Roles, Permissions.ManageUsers))
        {
            throw new ErrorCodeException(GeneralErrors.Forbidden);
        }
    }



    private static UserRole? RoleOf(IReadOnlyCollection<string> roles)
    {
        if (roles.Contains(AppRoles.Admin, StringComparer.Ordinal))
        {
            return UserRole.Admin;
        }

        if (roles.Contains(AppRoles.Editor, StringComparer.Ordinal))
        {
            return UserRole.Editor;
        }

        return roles.Contains(AppRoles.Viewer, StringComparer.Ordinal)
            ? UserRole.Viewer
            : null;
    }



    private static string NameOf
    (
        string? displayName,
        string email,
        Guid oid
    )
    {
        if (!string.IsNullOrWhiteSpace(displayName))
        {
            return displayName;
        }

        return email.Length > 0
            ? email
            : oid.ToString();
    }
}
