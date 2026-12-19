namespace Wolfgang.Barefoot.Web;

/// <summary>
/// The words the shell shows about the product (ADR 0009 §4, DESIGN §12): its display name, which is
/// a string and not a code name, the nominative tagline that always follows it, and the
/// not-affiliated statement every page footer carries.
/// </summary>
internal static class ProductText
{
    /// <summary>The product's display name; a placeholder until the name is settled.</summary>
    public const string Name = "Barefoot Vacation";

    /// <summary>The tagline that follows the name wherever it appears.</summary>
    public const string Tagline = "for Sandals & Beaches resorts";

    /// <summary>The statement in every page footer, as the locked mockup words it (docs/mockups/v2).</summary>
    public const string NotAffiliated =
        Name + " is an independent tool and is not affiliated with or endorsed by Sandals Resorts International. "
        + "\u201cSandals\u201d and \u201cBeaches\u201d are trademarks of their owner and are used only to identify the resorts this tool searches. "
        + "Prices come from the public booking site and may change at any time.";
}
