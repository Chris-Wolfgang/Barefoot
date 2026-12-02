using Wolfgang.Barefoot.Contracts.Issues;

namespace Wolfgang.Barefoot.Core.Issues;

/// <summary>
/// Something to bring to one person's attention (ADR 0008 §7).
/// </summary>
public sealed record NewIssue
{
    /// <summary>The user the issue is shown to.</summary>
    public required Guid UserId { get; init; }



    /// <summary>What the issue is about.</summary>
    public required IssueKind Kind { get; init; }



    /// <summary>The issue in one sentence, naming the search, resort or airport.</summary>
    public required string Subject { get; init; }



    /// <summary>What will make the issue go away, in one sentence.</summary>
    public required string ResolvesWhen { get; init; }



    /// <summary>
    /// The id of what the issue is about (a search, a digest or an airport), or
    /// <see langword="null"/> when it is about no single thing.
    /// </summary>
    public Guid? TargetId { get; init; }



    /// <summary>When the issue is raised.</summary>
    public required DateTimeOffset RaisedUtc { get; init; }
}
