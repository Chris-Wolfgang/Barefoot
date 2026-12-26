using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Business.Issues;

/// <summary>
/// The caller's Open issues (ADR 0008 §7): their own unresolved issues, of the kinds they may see
/// (<see cref="IssueKinds.VisibleTo"/>), listed and acknowledged, and for an Admin resolved by hand
/// when nothing resolves them on their own (Barefoot#1028).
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
    /// <param name="clock">Says when an issue is acknowledged or resolved by hand.</param>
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



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.NotSignedIn"/>: the caller is not a person (no <c>oid</c>);
    /// <see cref="GeneralErrors.Forbidden"/>: the caller lacks <see cref="Permissions.ResolveIssues"/>;
    /// <see cref="IssueErrors.NoteTooLong"/>: the note is longer than <see cref="IssueErrors.MaxNoteLength"/>;
    /// <see cref="IssueErrors.NotFound"/>: <paramref name="id"/> is not one of the caller's unresolved
    /// issues; <see cref="IssueErrors.ResolvesItself"/>: the issue's kind is not one of
    /// <see cref="IssueKinds.ResolvableByHand"/>.
    /// </exception>
    public async Task<IReadOnlyList<OpenIssueResponse>> ResolveAsync(Guid id, ResolveIssueRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userId = SignedIn;

        if (!RolePermissions.Grants(_caller.Roles, Permissions.ResolveIssues))
        {
            throw new ErrorCodeException(GeneralErrors.Forbidden);
        }

        var note = NoteOf(request.Note);
        var kinds = Kinds;

        var open = await _store
            .ListOpenAsync(userId, kinds, cancellationToken)
            .ConfigureAwait(false);

        var issue = open.FirstOrDefault(candidate => candidate.Id == id)
            ?? throw new ErrorCodeException(IssueErrors.NotFound, id);

        if (!IssueKinds.ResolvableByHand.Contains(issue.Kind))
        {
            throw new ErrorCodeException(IssueErrors.ResolvesItself, id, issue.ResolvesWhen);
        }

        await _store
            .ResolveByHandAsync(issue.Kind, issue.TargetId, userId, note, _clock.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);

        return await _store
            .ListOpenAsync(userId, kinds, cancellationToken)
            .ConfigureAwait(false);
    }



    /// <summary>The note as it is stored: trimmed, and <see langword="null"/> when there is none.</summary>
    /// <exception cref="ErrorCodeException">
    /// <see cref="IssueErrors.NoteTooLong"/>: the trimmed note is longer than <see cref="IssueErrors.MaxNoteLength"/>.
    /// </exception>
    private static string? NoteOf(string? note)
    {
        var trimmed = note?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length <= IssueErrors.MaxNoteLength
            ? trimmed
            : throw new ErrorCodeException(IssueErrors.NoteTooLong, IssueErrors.MaxNoteLength);
    }



    private Guid SignedIn => _caller.PersonId ?? throw new ErrorCodeException(GeneralErrors.NotSignedIn);

    private IReadOnlyCollection<IssueKind> Kinds => IssueKinds.VisibleTo(_caller.Roles.Contains(AppRoles.Admin, StringComparer.Ordinal));
}
