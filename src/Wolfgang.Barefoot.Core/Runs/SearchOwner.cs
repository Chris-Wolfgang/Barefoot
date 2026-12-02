namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// Who a search belongs to and what it is called: what a run needs to tell the owner about it.
/// </summary>
/// <param name="OwnerId">The owner of the search.</param>
/// <param name="Name">The search's name.</param>
public sealed record SearchOwner(Guid OwnerId, string Name);
