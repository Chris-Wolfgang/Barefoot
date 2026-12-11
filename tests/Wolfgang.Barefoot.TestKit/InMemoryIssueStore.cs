using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Issues;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// Open issues held in memory, for tests of code that raises or resolves them. Like the real
/// store, it raises an issue once per person, kind and thing while it is open.
/// </summary>
public sealed class InMemoryIssueStore : IIssueStore
{
    private readonly List<NewIssue> _open = [];

    private readonly List<NewIssue> _raised = [];

    private readonly List<Guid> _admins = [];

    private readonly List<NewIssue> _adminIssues = [];



    /// <summary>Every issue that was raised, in the order raised, resolved or not.</summary>
    public IReadOnlyList<NewIssue> Raised => _raised;



    /// <summary>The issues that are open now.</summary>
    public IReadOnlyList<NewIssue> Open => _open;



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

        if (_open.Exists(open => open.UserId == issue.UserId && open.Kind == issue.Kind && open.TargetId == issue.TargetId))
        {
            return Task.FromResult(false);
        }

        _open.Add(issue);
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
            _open.RemoveAll(open => open.Kind == kind && open.TargetId == targetId)
                + _adminIssues.RemoveAll(open => open.Kind == kind && open.TargetId == targetId)
        );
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
}
