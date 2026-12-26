using Wolfgang.Barefoot.Contracts.Issues;

namespace Wolfgang.Barefoot.Core.Issues;

/// <summary>
/// Where open issues are raised and put right by the parts of the system that notice them
/// (ADR 0008 §7), and listed and acknowledged for <see cref="IIssueService"/>.
/// </summary>
public interface IIssueStore
{
    /// <summary>
    /// Raises an issue, unless the same person already has one of the same kind about the same
    /// thing that is not resolved yet.
    /// </summary>
    /// <param name="issue">The issue.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>Whether the issue was raised; <see langword="false"/> when one was already open.</returns>
    Task<bool> RaiseAsync(NewIssue issue, CancellationToken cancellationToken);



    /// <summary>
    /// Marks every open issue of a kind about one thing as put right, for every person who has one.
    /// </summary>
    /// <param name="kind">What the issues are about.</param>
    /// <param name="targetId">The thing they are about, or <see langword="null"/> for issues about no single thing.</param>
    /// <param name="resolvedUtc">When it was put right.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>How many issues were resolved.</returns>
    Task<int> ResolveAsync
    (
        IssueKind kind,
        Guid? targetId,
        DateTimeOffset resolvedUtc,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// Marks every open issue of a kind about any of the given things as put right, for every person
    /// who has one, in one call: the same as <see cref="ResolveAsync"/> once per thing.
    /// </summary>
    /// <param name="kind">What the issues are about.</param>
    /// <param name="targetIds">The things they are about. None resolves nothing.</param>
    /// <param name="resolvedUtc">When they were put right.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>How many issues were resolved.</returns>
    Task<int> ResolveEachAsync
    (
        IssueKind kind,
        IReadOnlyCollection<Guid> targetIds,
        DateTimeOffset resolvedUtc,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// A person's issues of the given kinds that are not resolved, the newest first.
    /// </summary>
    /// <param name="userId">The person.</param>
    /// <param name="kinds">The kinds the person may see.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<IReadOnlyList<OpenIssueResponse>> ListOpenAsync
    (
        Guid userId,
        IReadOnlyCollection<IssueKind> kinds,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// Marks one of a person's unresolved issues as acknowledged, unless it already is.
    /// </summary>
    /// <param name="userId">The person.</param>
    /// <param name="issueId">The issue.</param>
    /// <param name="kinds">The kinds the person may see.</param>
    /// <param name="acknowledgedUtc">When it was acknowledged.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// The issue as it then stands, or <see langword="null"/> when the person has no such unresolved
    /// issue of those kinds.
    /// </returns>
    Task<OpenIssueResponse?> AcknowledgeAsync
    (
        Guid userId,
        Guid issueId,
        IReadOnlyCollection<IssueKind> kinds,
        DateTimeOffset acknowledgedUtc,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// Marks every unresolved issue of a person, of the given kinds, that is not acknowledged yet as
    /// acknowledged.
    /// </summary>
    /// <param name="userId">The person.</param>
    /// <param name="kinds">The kinds the person may see.</param>
    /// <param name="acknowledgedUtc">When they were acknowledged.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>How many issues were acknowledged.</returns>
    Task<int> AcknowledgeAllAsync
    (
        Guid userId,
        IReadOnlyCollection<IssueKind> kinds,
        DateTimeOffset acknowledgedUtc,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// Raises an issue for every Admin, the seeded "Unassigned" user aside, who does not already have
    /// one of the same kind about the same thing open (DESIGN §12, the Admin-only issues).
    /// </summary>
    /// <param name="issue">
    /// The issue. Its <see cref="NewIssue.UserId"/> is not used: each Admin is the person it is raised for.
    /// </param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>How many Admins it was raised for.</returns>
    Task<int> RaiseForAdminsAsync(NewIssue issue, CancellationToken cancellationToken);



    /// <summary>
    /// Marks every open issue of a kind about one thing as resolved by hand, for every person who has
    /// one, and stores who resolved it and their note with each (Barefoot#1028).
    /// </summary>
    /// <param name="kind">What the issues are about.</param>
    /// <param name="targetId">The thing they are about, or <see langword="null"/> for issues about no single thing.</param>
    /// <param name="resolvedByUserId">The Admin who resolved them.</param>
    /// <param name="note">Why, or <see langword="null"/> for no note.</param>
    /// <param name="resolvedUtc">When they were resolved.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>How many issues were resolved.</returns>
    Task<int> ResolveByHandAsync
    (
        IssueKind kind,
        Guid? targetId,
        Guid resolvedByUserId,
        string? note,
        DateTimeOffset resolvedUtc,
        CancellationToken cancellationToken
    );
}
