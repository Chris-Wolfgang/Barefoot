using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Issues;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// Open issues held in memory, for tests of code that raises or resolves them. Like the real
/// store, it raises an issue once per person, kind and thing while it is open, and it holds an
/// Admin's issues with everyone else's, so they are listed, acknowledged and resolved the same way.
/// </summary>
public sealed class InMemoryIssueStore : IIssueStore
{
    private readonly List<Held> _open = [];

    private readonly List<NewIssue> _raised = [];

    private readonly List<Guid> _admins = [];

    private readonly List<HandResolve> _resolvedByHand = [];



    /// <summary>Every issue that was raised, in the order raised, resolved or not.</summary>
    public IReadOnlyList<NewIssue> Raised => _raised;



    /// <summary>
    /// The issues raised by <see cref="RaiseAsync"/> that are open now. The Admin issues are in
    /// <see cref="OpenForAdmins"/> instead.
    /// </summary>
    public IReadOnlyList<NewIssue> Open => [.. _open.Where(held => !held.ForAdmins).Select(held => held.Issue)];



    /// <summary>
    /// The issues raised by <see cref="RaiseForAdminsAsync"/> that are open now, one per Admin. They are
    /// not in <see cref="Open"/> or <see cref="Raised"/>, but the store lists, acknowledges, resolves and
    /// dedupes them with the others, as the real store does.
    /// </summary>
    public IReadOnlyList<NewIssue> OpenForAdmins => [.. _open.Where(held => held.ForAdmins).Select(held => held.Issue)];



    /// <summary>
    /// Every call of <see cref="ResolveByHandAsync"/>, in order: what was resolved, by whom, with what
    /// note, when, and how many open issues it took.
    /// </summary>
    public IReadOnlyList<HandResolve> ResolvedByHand => _resolvedByHand;



    /// <summary>
    /// How many times issues were put right: each call of <see cref="ResolveAsync"/> or
    /// <see cref="ResolveEachAsync"/> counts once, as each is one trip to the real store.
    /// </summary>
    public int ResolveCallCount { get; private set; }



    /// <summary>
    /// Makes these people the Admins <see cref="RaiseForAdminsAsync"/> raises issues for. There are none
    /// until a test says so.
    /// </summary>
    /// <param name="admins">The Admins' ids.</param>
    public void HoldAdmins(params Guid[] admins)
    {
        _admins.AddRange(admins);
    }



    /// <inheritdoc />
    public Task<bool> RaiseAsync(NewIssue issue, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(issue);
        cancellationToken.ThrowIfCancellationRequested();

        if (IsOpen(issue.UserId, issue))
        {
            return Task.FromResult(false);
        }

        _open.Add(new Held(issue, Guid.NewGuid(), forAdmins: false));
        _raised.Add(issue);

        return Task.FromResult(true);
    }



    /// <inheritdoc />
    public Task<int> ResolveAsync
    (
        IssueKind kind,
        Guid? targetId,
        DateTimeOffset resolvedUtc,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ResolveCallCount++;

        return Task.FromResult
        (
            _open.RemoveAll(held => held.Issue.Kind == kind && held.Issue.TargetId == targetId)
        );
    }



    /// <inheritdoc />
    public Task<int> ResolveEachAsync
    (
        IssueKind kind,
        IReadOnlyCollection<Guid> targetIds,
        DateTimeOffset resolvedUtc,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(targetIds);
        cancellationToken.ThrowIfCancellationRequested();
        ResolveCallCount++;

        return Task.FromResult
        (
            _open.RemoveAll(held => held.Issue.Kind == kind && held.Issue.TargetId is { } targetId && targetIds.Contains(targetId))
        );
    }



    /// <inheritdoc />
    public Task<IReadOnlyList<OpenIssueResponse>> ListOpenAsync
    (
        Guid userId,
        IReadOnlyCollection<IssueKind> kinds,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(kinds);
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<OpenIssueResponse> open =
        [
            .. Visible(userId, kinds)
                .OrderByDescending(held => held.Issue.RaisedUtc)
                .ThenByDescending(held => held.Id)
                .Select(held => held.Response),
        ];

        return Task.FromResult(open);
    }



    /// <inheritdoc />
    public Task<OpenIssueResponse?> AcknowledgeAsync
    (
        Guid userId,
        Guid issueId,
        IReadOnlyCollection<IssueKind> kinds,
        DateTimeOffset acknowledgedUtc,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(kinds);
        cancellationToken.ThrowIfCancellationRequested();

        var held = Visible(userId, kinds).SingleOrDefault(candidate => candidate.Id == issueId);

        if (held is null)
        {
            return Task.FromResult<OpenIssueResponse?>(null);
        }

        held.AcknowledgedUtc ??= acknowledgedUtc;

        return Task.FromResult<OpenIssueResponse?>(held.Response);
    }



    /// <inheritdoc />
    public Task<int> AcknowledgeAllAsync
    (
        Guid userId,
        IReadOnlyCollection<IssueKind> kinds,
        DateTimeOffset acknowledgedUtc,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(kinds);
        cancellationToken.ThrowIfCancellationRequested();

        var unacknowledged = Visible(userId, kinds)
            .Where(held => held.AcknowledgedUtc is null)
            .ToList();

        foreach (var held in unacknowledged)
        {
            held.AcknowledgedUtc = acknowledgedUtc;
        }

        return Task.FromResult(unacknowledged.Count);
    }



    /// <inheritdoc />
    public Task<int> RaiseForAdminsAsync(NewIssue issue, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(issue);
        cancellationToken.ThrowIfCancellationRequested();

        var raised = _admins
            .Where(admin => !IsOpen(admin, issue))
            .Select(admin => new Held(issue with { UserId = admin }, Guid.NewGuid(), forAdmins: true))
            .ToList();

        _open.AddRange(raised);

        return Task.FromResult(raised.Count);
    }



    /// <inheritdoc />
    public Task<int> ResolveByHandAsync
    (
        IssueKind kind,
        Guid? targetId,
        Guid resolvedByUserId,
        string? note,
        DateTimeOffset resolvedUtc,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var count = _open.RemoveAll(held => held.Issue.Kind == kind && held.Issue.TargetId == targetId);

        _resolvedByHand.Add(new HandResolve(kind, targetId, resolvedByUserId, note, resolvedUtc, count));

        return Task.FromResult(count);
    }



    private bool IsOpen(Guid userId, NewIssue issue)
    {
        return _open.Exists(held => held.Issue.UserId == userId && held.Issue.Kind == issue.Kind && held.Issue.TargetId == issue.TargetId);
    }



    private IEnumerable<Held> Visible(Guid userId, IReadOnlyCollection<IssueKind> kinds)
    {
        return _open.Where(held => held.Issue.UserId == userId && kinds.Contains(held.Issue.Kind));
    }



    /// <summary>
    /// One call of <see cref="ResolveByHandAsync"/>.
    /// </summary>
    /// <param name="Kind">What the issues are about.</param>
    /// <param name="TargetId">The thing they are about.</param>
    /// <param name="ResolvedByUserId">The Admin who resolved them.</param>
    /// <param name="Note">The Admin's note, if any.</param>
    /// <param name="ResolvedUtc">When they were resolved.</param>
    /// <param name="Count">How many open issues it resolved.</param>
    public sealed record HandResolve
    (
        IssueKind Kind,
        Guid? TargetId,
        Guid ResolvedByUserId,
        string? Note,
        DateTimeOffset ResolvedUtc,
        int Count
    );



    /// <summary>
    /// An open issue with the id and acknowledgement the store gives it, and whether it was raised for
    /// the Admins.
    /// </summary>
    private sealed class Held(NewIssue issue, Guid id, bool forAdmins)
    {
        public NewIssue Issue { get; } = issue;

        public Guid Id { get; } = id;

        public bool ForAdmins { get; } = forAdmins;

        public DateTimeOffset? AcknowledgedUtc { get; set; }

        public OpenIssueResponse Response =>
            new(Id, Issue.Kind, Issue.Subject, Issue.ResolvesWhen, Issue.TargetId, Issue.RaisedUtc, AcknowledgedUtc);
    }
}
