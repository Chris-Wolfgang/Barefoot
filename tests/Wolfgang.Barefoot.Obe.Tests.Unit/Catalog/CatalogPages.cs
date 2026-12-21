using System.Text;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Catalog;

/// <summary>
/// Hand-made Vacation pages, shaped like the one docs/API-NOTES.md describes ("Catalogs"): the lists
/// sit as flat JSON objects inside script strings, beside markup, a style sheet and the resort list.
/// </summary>
internal static class CatalogPages
{
    /// <summary>The resorts: two with a gateway, one without, all with their names padded.</summary>
    internal const string Resorts =
        """
        [{"rstCode":"RA","name":" Bay Resort ","country":"St. Lucia"},
         {"rstCode":"RB","name":"Hill Resort \u0026 Spa","country":"Jamaica"},
         {"rstCode":"RC","name":"Cove Resort","country":"Antigua"}]
        """;

    /// <summary>The gateways of the first two resorts.</summary>
    internal const string Gateways =
        """
        [{"resortCode":"RA","country":"St. Lucia","city":"Vieux Fort","gateway":"UVF"},
         {"resortCode":"RB","country":"Jamaica","city":"Montego Bay","gateway":"MBJ"}]
        """;

    /// <summary>Three airports: one with a state, one with a blank state, one with none.</summary>
    internal const string Airports =
        """
        [{"gateway":"PHL","airportName":"Philadelphia Intl","city":"Philadelphia","state":"PA","country":"United States"},
         {"gateway":"UVF","airportName":"Hewanorra Intl","city":"Vieux Fort","state":" ","country":"St. Lucia"},
         {"gateway":"MBJ","airportName":"Sangster Intl","city":"Montego Bay","country":"Jamaica"}]
        """;



    /// <summary>
    /// The whole page, with each list in its own script string.
    /// </summary>
    /// <returns>The page's markup.</returns>
    internal static string Vacation()
    {
        return Page(Resorts, Gateways, Airports);
    }



    /// <summary>
    /// A page with the given page data, each piece written into a script string once.
    /// </summary>
    /// <param name="data">The page data, as JSON.</param>
    /// <returns>The page's markup.</returns>
    internal static string Page(params string[] data)
    {
        var page = new StringBuilder()
            .Append("<!DOCTYPE html><html><head><style>.form{display:block}</style></head><body>")
            .Append("<select name=\"rstCode\"><option value=\"\">Resort</option><option value=\"RA\">Bay Resort</option></select>");

        foreach (var piece in data)
        {
            page
                .Append("<script>push([1,\"")
                .Append(Escaped(piece))
                .Append("\"])</script>");
        }

        return page
            .Append("</body></html>")
            .ToString();
    }



    /// <summary>
    /// Writes text into a script string: each backslash and each quote gets a backslash.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text as it stands inside the string.</returns>
    internal static string Escaped(string text)
    {
        return text
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);
    }
}
