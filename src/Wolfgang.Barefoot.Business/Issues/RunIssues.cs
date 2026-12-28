using System.Globalization;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Issues;

namespace Wolfgang.Barefoot.Business.Issues;

/// <summary>
/// The open issues a run raises for the owner of a search it could not run in full
/// (DESIGN §4; ADR 0008 §7): what each says and what clears it.
/// </summary>
public static class RunIssues
{
    /// <summary>The longest subject an issue stores.</summary>
    public const int MaxSubjectLength = 200;

    private const string Ellipsis = "…";



    /// <summary>
    /// The issue for a search whose one-time check-in window has passed.
    /// </summary>
    /// <param name="ownerId">The owner of the search.</param>
    /// <param name="searchId">The search; the issue's action opens it.</param>
    /// <param name="searchName">The search's name.</param>
    /// <param name="raisedUtc">When the run noticed.</param>
    public static NewIssue WindowPassed
    (
        Guid ownerId,
        Guid searchId,
        string searchName,
        DateTimeOffset raisedUtc
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(searchName);

        return new NewIssue
        {
            UserId = ownerId,
            Kind = IssueKind.WindowPassed,
            Subject = Clip($"The check-in window of \"{searchName.Trim()}\" has passed, and the search is no longer run."),
            ResolvesWhen = "Set a new check-in window and activate the search again.",
            TargetId = searchId,
            RaisedUtc = raisedUtc,
        };
    }



    /// <summary>
    /// The issue for a resort of a person's searches that the booking site does not list.
    /// </summary>
    /// <param name="ownerId">The owner of a search that has the resort.</param>
    /// <param name="resortId">The resort; one issue per person and resort, however many searches have it.</param>
    /// <param name="resortName">The resort's name.</param>
    /// <param name="raisedUtc">When the run noticed.</param>
    public static NewIssue ResortOffline
    (
        Guid ownerId,
        Guid resortId,
        string resortName,
        DateTimeOffset raisedUtc
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resortName);

        return new NewIssue
        {
            UserId = ownerId,
            Kind = IssueKind.ResortOffline,
            Subject = Clip($"{resortName.Trim()} is offline on the booking site and is skipped in your searches."),
            ResolvesWhen = "The booking site lists the resort again.",
            TargetId = resortId,
            RaisedUtc = raisedUtc,
        };
    }



    /// <summary>
    /// The issue for a search whose digest could not be delivered to one of its addresses.
    /// </summary>
    /// <param name="ownerId">The owner of the search.</param>
    /// <param name="searchId">The search; one issue per search, however many addresses failed.</param>
    /// <param name="searchName">The search's name.</param>
    /// <param name="raisedUtc">When the delivery failed.</param>
    public static NewIssue DeliveryFailed
    (
        Guid ownerId,
        Guid searchId,
        string searchName,
        DateTimeOffset raisedUtc
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(searchName);

        return new NewIssue
        {
            UserId = ownerId,
            Kind = IssueKind.DeliveryFailed,
            Subject = Clip($"A digest of \"{searchName.Trim()}\" could not be delivered."),
            ResolvesWhen = "A digest of the search is delivered.",
            TargetId = searchId,
            RaisedUtc = raisedUtc,
        };
    }



    /// <summary>
    /// The issue for a search whose owner has no sign-in address, so its digest goes to its extra
    /// addresses only (Barefoot#889).
    /// </summary>
    /// <param name="ownerId">The owner of the search.</param>
    /// <param name="searchId">The search; the issue's action opens it.</param>
    /// <param name="searchName">The search's name.</param>
    /// <param name="raisedUtc">When the digest was stored.</param>
    public static NewIssue OwnerWithoutAddress
    (
        Guid ownerId,
        Guid searchId,
        string searchName,
        DateTimeOffset raisedUtc
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(searchName);

        return new NewIssue
        {
            UserId = ownerId,
            Kind = IssueKind.OwnerWithoutAddress,
            Subject = Clip($"Digests of \"{searchName.Trim()}\" are not e-mailed to you: your account has no e-mail address."),
            ResolvesWhen = "A digest of the search is made while your account has an e-mail address.",
            TargetId = searchId,
            RaisedUtc = raisedUtc,
        };
    }



    /// <summary>
    /// The Admin-only issue: every digest of a send failed, so mail is likely failing for every user
    /// (DESIGN §12; Barefoot#116). It is about no single thing, so any later delivery puts it right.
    /// </summary>
    /// <param name="failedCount">How many digests failed.</param>
    /// <param name="raisedUtc">When they failed.</param>
    public static NewIssue AllDeliveriesFailed(int failedCount, DateTimeOffset raisedUtc)
    {
        return new NewIssue
        {
            // Not used: the store raises the issue for each Admin.
            UserId = Guid.Empty,
            Kind = IssueKind.AllDeliveriesFailed,
            Subject = string.Create(CultureInfo.InvariantCulture, $"Every digest of the last send failed: {failedCount} could not be delivered."),
            ResolvesWhen = "A digest is delivered.",
            RaisedUtc = raisedUtc,
        };
    }



    /// <summary>
    /// A subject no longer than the column that stores it.
    /// </summary>
    private static string Clip(string subject)
    {
        return subject.Length <= MaxSubjectLength
            ? subject
            : string.Concat(subject.AsSpan(0, MaxSubjectLength - Ellipsis.Length), Ellipsis);
    }
}
