using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Business.Issues;

/// <summary>
/// The caller's Open issues (ADR 0008 §7): their own unresolved issues, of the kinds they may see
/// (<see cref="IssueKinds.VisibleTo"/>), listed and acknowledged.
/// </summary>
public sealed class IssueService : IIssueService
{
    private readonly IIssueStore _store;

    private readonly ICaller _caller;

    private readonly TimeProvider _clock;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">Where the issues are.</param>
    /// <param name="caller">Who the work is done for.</param>
    /// <param name="clock">Says when an issue is acknowledged.</param>
    public IssueService
    (
        IIssueStore store,
        ICaller caller,
        TimeProvider clock
    )
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(clock);

        _store = store;
        _caller = caller;
        _clock = clock;
    }



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.NotSignedIn"/>: the caller is not a person (no <c>oid</c>).
    /// </exception>
    public Task<IReadOnlyList<OpenIssueResponse>> ListAsync(CancellationToken cancellationToken)
    {
        return _store.ListOpenAsync(SignedIn, Kinds, cancellationToken);
    }



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.NotSignedIn"/>: the caller is not a person (no <c>oid</c>);
    /// <see cref="IssueErrors.NotFound"/>: <paramref name="id"/> is not one of the caller's unresolved
    /// issues that they may see.
    /// </exception>
    public async Task<OpenIssueResponse> AcknowledgeAsync(Guid id, CancellationToken cancellationToken)
    {
        var acknowledged = await _store
            .AcknowledgeAsync(SignedIn, id, Kinds, _clock.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);

        return acknowledged ?? throw new ErrorCodeException(IssueErrors.NotFound, id);
    }



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.NotSignedIn"/>: the caller is not a person (no <c>oid</c>).
    /// </exception>
    public async Task<IReadOnlyList<OpenIssueResponse>> AcknowledgeAllAsync(CancellationToken cancellationToken)
    {
        var userId = SignedIn;

        await _store
            .AcknowledgeAllAsync(userId, Kinds, _clock.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);

        return await _store
            .ListOpenAsync(userId, Kinds, cancellationToken)
            .ConfigureAwait(false);
    }



    private Guid SignedIn => _caller.PersonId ?? throw new ErrorCodeException(GeneralErrors.NotSignedIn);

    private IReadOnlyCollection<IssueKind> Kinds => IssueKinds.VisibleTo(_caller.Roles.Contains(AppRoles.Admin, StringComparer.Ordinal));
}
