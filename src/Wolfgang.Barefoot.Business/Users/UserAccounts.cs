using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Business.Users;

/// <summary>
/// The people who have signed in (ADR 0004 §8, ADR 0005; Barefoot#58): it records a sign-in,
/// reads a person's row and records that they accepted the terms.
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
        ArgumentNullException.ThrowIfNull(signIn);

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



    private async Task<UserResponse> ResponseOfAsync(StoredUser user, CancellationToken cancellationToken)
    {
        var limit = await _settings
            .GetAsync(RunSettings.MaxActiveSearchesPerUser, cancellationToken)
            .ConfigureAwait(false);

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
}
