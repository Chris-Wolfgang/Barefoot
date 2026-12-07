namespace Wolfgang.Barefoot.Contracts.Searches;

/// <summary>
/// Narrows the list of searches (DESIGN §4). Every member is optional; with none set the list is not
/// narrowed.
/// </summary>
/// <param name="Status">Only searches in this status.</param>
/// <param name="Find">
/// Only searches whose name contains this text, or that name a resort or a departure airport whose
/// code or name contains it. Case is ignored.
/// </param>
public sealed record SearchFilter(SearchStatus? Status = null, string? Find = null);
