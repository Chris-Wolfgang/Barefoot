using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Business.Users;

/// <summary>
/// The people who have signed in (ADR 0004 §8, ADR 0005; Barefoot#58): it records a sign-in,
/// reads a person's row and the list of everyone, records that they accepted the terms, changes
/// their preferences and ends their sessions.
/// </summary>
public sealed class UserAccounts
{
    private readonly IUserStore _store;

    private readonly ISettings _settings;

    private readonly TimeProvider _clock;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">The people who have signed in.</param>
    /// <param name="settings">The settings.</param>
    /// <param name="clock">The clock.</param>
    public UserAccounts
    (
        IUserStore store,
        ISettings settings,
        TimeProvider clock
    )
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(clock);

        _store = store;
        _settings = settings;
        _clock = clock;
    }



    /// <summary>
    /// Records that a person signed in: stores them the first time, and afterwards brings their
    /// name, address, role and last-seen instant up to date. Safe to repeat.
    /// </summary>
    /// <param name="signIn">What the sign-in says about the person.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    public async Task<UserResponse> SignInAsync(SignIn signIn, CancellationToken cancellationToken)
    {
        var user = await _store
            .RecordSignInAsync(signIn, _clock.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);

        return await ResponseOfAsync(user, cancellationToken).ConfigureAwait(false);
    }



    /// <summary>
    /// One person's row.
    /// </summary>
    /// <param name="oid">The person's object id in the directory.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="UserErrors.NotFound"/>: nobody with that id has signed in.
    /// </exception>
    public async Task<UserResponse> GetAsync(Guid oid, CancellationToken cancellationToken)
    {
        var user = await _store.FindAsync(oid, cancellationToken).ConfigureAwait(false)
            ?? throw new ErrorCodeException(UserErrors.NotFound, oid);

        return await ResponseOfAsync(user, cancellationToken).ConfigureAwait(false);
    }



    /// <summary>
    /// Records that a person accepted the terms of use (ADR 0008 §6; Barefoot#59). Accepting the
    /// version already accepted changes nothing.
    /// </summary>
    /// <param name="oid">The person's object id in the directory.</param>
    /// <param name="request">The version the person ticked.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="UserErrors.TermsVersionNotCurrent"/>: the version is not the one in force;
    /// <see cref="UserErrors.NotFound"/>: nobody with that id has signed in.
    /// </exception>
    public async Task<UserResponse> AcceptDisclaimerAsync
    (
        Guid oid,
        AcceptDisclaimerRequest request,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Version != Terms.CurrentVersion)
        {
            throw new ErrorCodeException(UserErrors.TermsVersionNotCurrent, request.Version, Terms.CurrentVersion);
        }

        var user = await _store.AcceptTermsAsync(oid, request.Version, _clock.GetUtcNow(), cancellationToken).ConfigureAwait(false)
            ?? throw new ErrorCodeException(UserErrors.NotFound, oid);

        return await ResponseOfAsync(user, cancellationToken).ConfigureAwait(false);
    }



    /// <summary>
    /// One page of the people who have signed in, narrowed by the filter, in name order unless the
    /// page asks for the other way round.
    /// </summary>
    /// <param name="filter">Which people.</param>
    /// <param name="page">Which page.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException"><see cref="PageErrors.Malformed"/>: the page asked for is not valid.</exception>
    public async Task<Page<UserResponse>> ListAsync
    (
        UserFilter filter,
        PageRequest page,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(filter);

        var query = PageQuery.TryResolve(page, UserLists.Fields, UserLists.ByName, FilterOf(filter), out var resolved)
            ? resolved
            : throw new ErrorCodeException(PageErrors.Malformed);

        var stored = await _store
            .ListAsync(filter, query, cancellationToken)
            .ConfigureAwait(false);

        var limit = await ActiveSearchLimitAsync(cancellationToken).ConfigureAwait(false);

        return new Page<UserResponse>
        (
            stored
                .Items
                .Select(user => ResponseOf(user, limit))
                .ToList(),
            stored.NextCursor,
            stored.PreviousCursor,
            stored.FirstItemIndex,
            stored.TotalCount
        );
    }



    /// <summary>
    /// Changes a person's own preferences (Barefoot#384), when their row is still at the version
    /// they read.
    /// </summary>
    /// <param name="oid">The person's object id in the directory.</param>
    /// <param name="version">The version their row was read at.</param>
    /// <param name="request">The preferences.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// A rule the preferences break (<see cref="ProfileEntry.Of"/>); <see cref="UserErrors.NotFound"/>:
    /// nobody with that id has signed in; <see cref="PreconditionErrors.Failed"/>: their row changed
    /// since it was read.
    /// </exception>
    public async Task<UserResponse> UpdateProfileAsync
    (
        Guid oid,
        long version,
        UpdateProfileRequest request,
        CancellationToken cancellationToken
    )
    {
        var profile = ProfileEntry.Of(request);

        await RequireKnownAsync(oid, cancellationToken).ConfigureAwait(false);

        var user = await _store.UpdateProfileAsync(oid, version, profile, cancellationToken).ConfigureAwait(false)
            ?? throw new ErrorCodeException(PreconditionErrors.Failed);

        return await ResponseOfAsync(user, cancellationToken).ConfigureAwait(false);
    }



    /// <summary>
    /// Ends every session a person has (ADR 0005): a sign-in older than the clock's instant is no
    /// longer honoured. It is applied when their row is still at the version the caller read.
    /// </summary>
    /// <param name="oid">The person's object id in the directory.</param>
    /// <param name="version">The version their row was read at.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="UserErrors.NotFound"/>: nobody with that id has signed in;
    /// <see cref="PreconditionErrors.Failed"/>: their row changed since it was read.
    /// </exception>
    public async Task<UserResponse> SignOutEverywhereAsync
    (
        Guid oid,
        long version,
        CancellationToken cancellationToken
    )
    {
        await RequireKnownAsync(oid, cancellationToken).ConfigureAwait(false);

        var user = await _store.EndSessionsAsync(oid, version, _clock.GetUtcNow(), cancellationToken).ConfigureAwait(false)
            ?? throw new ErrorCodeException(PreconditionErrors.Failed);

        return await ResponseOfAsync(user, cancellationToken).ConfigureAwait(false);
    }



    /// <summary>
    /// Refuses a change to a person nobody knows. A versioned write that then finds no row has met
    /// a row at another version: the store changes nothing, and the caller is told to reload.
    /// </summary>
    /// <exception cref="ErrorCodeException"><see cref="UserErrors.NotFound"/>: nobody with that id has signed in.</exception>
    private async Task RequireKnownAsync(Guid oid, CancellationToken cancellationToken)
    {
        _ = await _store.FindAsync(oid, cancellationToken).ConfigureAwait(false)
            ?? throw new ErrorCodeException(UserErrors.NotFound, oid);
    }



    private async Task<UserResponse> ResponseOfAsync(StoredUser user, CancellationToken cancellationToken)
    {
        return ResponseOf(user, await ActiveSearchLimitAsync(cancellationToken).ConfigureAwait(false));
    }



    private ValueTask<int> ActiveSearchLimitAsync(CancellationToken cancellationToken)
    {
        return _settings.GetAsync(RunSettings.MaxActiveSearchesPerUser, cancellationToken);
    }



    private static UserResponse ResponseOf(StoredUser user, int limit)
    {
        return new UserResponse
        (
            user.Oid,
            user.DisplayName,
            user.Email,
            user.Role,
            user.ActiveSearchCount,
            limit,
            user.LastSeenUtc,
            user.DisclaimerVersionAccepted,
            user.DisclaimerAcceptedUtc,
            CanOwnSearch: user.DisclaimerVersionAccepted == Terms.CurrentVersion,
            user.TimeZoneId,
            user.DefaultAdultCount,
            user.DefaultChildCount,
            user.DefaultInfantCount,
            user.SessionsValidAfterUtc,
            user.Version
        );
    }



    /// <summary>
    /// The fingerprint of what narrows the list, which its cursors carry: a cursor from the list
    /// narrowed another way is refused, since the position and total it carries are not this list's.
    /// </summary>
    private static string FilterOf(UserFilter filter)
    {
        return PageFilter.Of
        (
            filter.Find,
            // Stryker disable once String : the fingerprint is only compared with itself, and PageFilter.Of tells any text, the empty one too, from a missing part, so another text changes nothing a test can see.
            filter.CanOwnSearchOnly ? "can-own-search" : null
        );
    }
}
