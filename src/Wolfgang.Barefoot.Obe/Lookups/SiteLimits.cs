namespace Wolfgang.Barefoot.Obe.Lookups;

/// <summary>
/// What the site can be asked so far, and the sentences for what it does not offer. A claim beyond
/// what has been captured of the site fails with a sentence that says so, rather than being typed
/// into a form whose effect nobody has seen (docs/API-NOTES.md, "Open points").
/// </summary>
internal static class SiteLimits
{
    /// <summary>The guests every capture of the site was made for, and the form's own choice: two adults.</summary>
    internal const int Adults = 2;



    /// <summary>
    /// Why a party cannot be looked up yet.
    /// </summary>
    /// <param name="adults">The adults.</param>
    /// <param name="children">The children.</param>
    /// <param name="infants">The infants.</param>
    /// <returns>The sentence, or <see langword="null"/> when the party is two adults.</returns>
    public static string? Guests(int adults, int children, int infants) =>
        adults == Adults && children == 0 && infants == 0
            ? null
            : "Only two adults can be looked up yet: how the site's form chooses guests has not been captured (docs/API-NOTES.md, open point 3).";



    /// <summary>
    /// What the site says when its resort list does not offer a resort, such as one that is offline.
    /// </summary>
    /// <param name="resortCode">The resort's code.</param>
    /// <returns>The sentence.</returns>
    public static string NotListed(string resortCode) =>
        $"The booking site does not list the resort {resortCode}.";
}
