using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Business.Results;

/// <summary>
/// What a run found for a search: the search as the run took it, the rows, and the run before.
/// </summary>
/// <param name="Search">The search as the run took it.</param>
/// <param name="Rows">Every room option the run found for the search, matching the digest filters or not.</param>
/// <param name="Previous">The run before it, or <see langword="null"/> when there is none.</param>
public sealed record SearchRunFound
(
    DigestSearch Search,
    IReadOnlyList<ResultRowResponse> Rows,
    PreviousRun? Previous
);
