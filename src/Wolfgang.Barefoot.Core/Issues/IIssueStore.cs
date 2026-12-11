using Wolfgang.Barefoot.Contracts.Issues;

namespace Wolfgang.Barefoot.Core.Issues;

/// <summary>
/// Where open issues are raised and put right by the parts of the system that notice them
/// (ADR 0008 §7). Listing and acknowledging them is <see cref="IIssueService"/>.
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
    /// Raises an issue for every Admin, the seeded "Unassigned" user aside, who does not already have
    /// one of the same kind about the same thing open (DESIGN §12, the Admin-only issues).
    /// </summary>
    /// <param name="issue">
    /// The issue. Its <see cref="NewIssue.UserId"/> is not used: each Admin is the person it is raised for.
    /// </param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>How many Admins it was raised for.</returns>
    Task<int> RaiseForAdminsAsync(NewIssue issue, CancellationToken cancellationToken);
}
