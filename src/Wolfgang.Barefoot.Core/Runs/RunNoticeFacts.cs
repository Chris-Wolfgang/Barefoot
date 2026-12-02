namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// The names a run needs to tell people what it left out: whose each search is, and what each
/// resort is called.
/// </summary>
/// <param name="Searches">The owner and name of each search that was asked for and exists.</param>
/// <param name="ResortNames">The name of each resort that was asked for and exists.</param>
public sealed record RunNoticeFacts
(
    IReadOnlyDictionary<Guid, SearchOwner> Searches,
    IReadOnlyDictionary<Guid, string> ResortNames
);
