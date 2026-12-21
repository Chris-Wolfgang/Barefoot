namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// The links a digest carries into the web UI (DESIGN §9): one for the whole digest and one per
/// resort, each landing on the results with the search and the run already chosen. The run is named
/// by the search's part of it (<see cref="DigestSearch.SearchRunId"/>), the id the Results screen
/// takes. The host that knows where the web UI lives implements it.
/// </summary>
public interface IDigestLinks
{
    /// <summary>
    /// The link that opens everything the run found for the search.
    /// </summary>
    /// <param name="runId">The search's part of the run.</param>
    /// <param name="searchId">The search.</param>
    Uri ForSearch(Guid runId, Guid searchId);



    /// <summary>
    /// The link that opens what the run found for the search at one resort.
    /// </summary>
    /// <param name="runId">The search's part of the run.</param>
    /// <param name="searchId">The search.</param>
    /// <param name="resortId">The resort.</param>
    Uri ForResort(Guid runId, Guid searchId, Guid resortId);
}
