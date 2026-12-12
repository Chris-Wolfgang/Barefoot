using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Issues;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// Open issues held in memory, for tests of code that raises or resolves them. Like the real
/// store, it raises an issue once per person, kind and thing while it is open.
/// </summary>
public sealed class InMemoryIssueStore : IIssueStore
{
    private readonly List<Held> _open = [];

    private readonly List<NewIssue> _raised = [];

    private readonly List<Guid> _admins = [];

    private readonly List<NewIssue> _adminIssues = [];



    /// <summary>Every issue that was raised, in the order raised, resolved or not.</summary>
    public IReadOnlyList<NewIssue> Raised => _raised;



    /// <summary>The issues that are open now.</summary>
    public IReadOnlyList<NewIssue> Open => [.. _open.Select(held => held.Issue)];



    /// <summary>
    /// The Admin-only issues that are open now, one per Admin, kept apart from <see cref="Open"/> and
    /// <see cref="Raised"/>.
    /// </summary>
    public IReadOnlyList<NewIssue> OpenForAdmins => _adminIssues;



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

        if (_open.Exists(held => held.Issue.UserId == issue.UserId && held.Issue.Kind == issue.Kind && held.Issue.TargetId == issue.TargetId))
        {
            return Task.FromResult(false);
        }

        _open.Add(new Held(issue, Guid.NewGuid()));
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

        return Task.FromResult
        (
            _open.RemoveAll(held => held.Issue.Kind == kind && held.Issue.TargetId == targetId)
                + _adminIssues.RemoveAll(open => open.Kind == kind && open.TargetId == targetId)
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
            .Where(admin => !_adminIssues.Exists(open => open.UserId == admin && open.Kind == issue.Kind && open.TargetId == issue.TargetId))
            .Select(admin => issue with { UserId = admin })
            .ToList();

        _adminIssues.AddRange(raised);

        return Task.FromResult(raised.Count);
    }



    private IEnumerable<Held> Visible(Guid userId, IReadOnlyCollection<IssueKind> kinds)
    {
        return _open.Where(held => held.Issue.UserId == userId && kinds.Contains(held.Issue.Kind));
    }



    /// <summary>An open issue with the id and acknowledgement the store gives it.</summary>
    private sealed class Held(NewIssue issue, Guid id)
    {
        public NewIssue Issue { get; } = issue;

        public Guid Id { get; } = id;

        public DateTimeOffset? AcknowledgedUtc { get; set; }

        public OpenIssueResponse Response =>
            new(Id, Issue.Kind, Issue.Subject, Issue.ResolvesWhen, Issue.TargetId, Issue.RaisedUtc, AcknowledgedUtc);
    }
}
