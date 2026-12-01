using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// Everything read for one digest (<see cref="DigestAssembly"/>): the search as the run took it,
/// what the run found, what the run before found, and how much of the search completed.
/// </summary>
public sealed record DigestParts
{
    /// <summary>The run the digest is for.</summary>
    public required Guid RunId { get; init; }

    /// <summary>The search as the run took it.</summary>
    public required DigestSearch Search { get; init; }

    /// <summary>What the run found for the search.</summary>
    public required DigestFound Found { get; init; }

    /// <summary>
    /// What the run before found for the search, or <see langword="null"/> when there is no run to
    /// compare with.
    /// </summary>
    public DigestFound? Previous { get; init; }

    /// <summary>How many of the search's lookups are done.</summary>
    public required DigestProgress Progress { get; init; }

    /// <summary>The date of the run, in the reader's time zone.</summary>
    public required DateOnly SearchedOn { get; init; }
}
