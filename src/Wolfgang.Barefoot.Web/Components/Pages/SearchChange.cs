using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Web.Components.Pages;

/// <summary>
/// One change a person asks for from a row of the searches list (Barefoot#71): the call that makes it,
/// which names the version the row was read at, and what the page says once it is made or refused.
/// </summary>
/// <param name="Doing">What the page says while the call runs.</param>
/// <param name="Done">What it says once the search is changed.</param>
/// <param name="Refused">What it says over the API's words when the search is not.</param>
/// <param name="SendAsync">Makes the call.</param>
public sealed record SearchChange
(
    string Doing,
    string Done,
    string Refused,
    Func<ISearchService, CancellationToken, Task> SendAsync
)
{
    /// <summary>Makes a Draft or an Inactive search Active.</summary>
    /// <param name="search">The row.</param>
    internal static SearchChange Activate(SearchResponse search)
    {
        var name = Quoted(search);

        return new SearchChange
        (
            $"Activating {name}\u2026",
            $"{name} is active.",
            $"{name} was not activated.",
            async (searches, cancellationToken) => _ = await searches.ActivateAsync(search.Id, search.Version, cancellationToken).ConfigureAwait(false)
        );
    }



    /// <summary>Makes an Active search Inactive. What it found is kept.</summary>
    /// <param name="search">The row.</param>
    internal static SearchChange Deactivate(SearchResponse search)
    {
        var name = Quoted(search);

        return new SearchChange
        (
            $"Deactivating {name}\u2026",
            $"{name} is inactive. Its results are kept.",
            $"{name} was not deactivated.",
            async (searches, cancellationToken) => _ = await searches.DeactivateAsync(search.Id, search.Version, cancellationToken).ConfigureAwait(false)
        );
    }



    /// <summary>Deletes a Draft that never ran.</summary>
    /// <param name="search">The row.</param>
    internal static SearchChange Delete(SearchResponse search)
    {
        var name = Quoted(search);

        return new SearchChange
        (
            $"Deleting {name}\u2026",
            $"{name} is deleted.",
            $"{name} was not deleted.",
            (searches, cancellationToken) => searches.DeleteAsync(search.Id, search.Version, cancellationToken)
        );
    }



    /// <summary>
    /// Whether a row offers to delete its search: only a Draft that never ran can be (DESIGN §4). The
    /// API decides again when it is asked.
    /// </summary>
    /// <param name="search">The row.</param>
    internal static bool CanDelete(SearchResponse search)
    {
        return search is { Status: SearchStatus.Draft, LastRun: null };
    }



    /// <summary>The search's name as a sentence names it.</summary>
    /// <param name="search">The row.</param>
    internal static string Quoted(SearchResponse search)
    {
        return "\u201c" + search.Definition.Name + "\u201d";
    }
}
