using Microsoft.AspNetCore.Http.HttpResults;

namespace Wolfgang.Barefoot.Web.Access;

/// <summary>
/// Where a person lands after signing in: the page they asked for, when it is one of this site's. The
/// address travels in the query of the sign-in page, so anyone can write one into a link.
/// </summary>
internal static class ReturnAddress
{
    /// <summary>The query parameter that carries the address.</summary>
    internal const string Parameter = "returnUrl";

    /// <summary>Where a person lands who asked for no page, or for an address that is not this site's.</summary>
    internal const string HomePath = "/";



    /// <summary>
    /// <paramref name="address"/> when it is a path of this site, otherwise <see cref="HomePath"/>. An absolute
    /// address, one a browser reads as another host (<c>//example.com</c>, <c>/\example.com</c>) and one
    /// with a control character, which a browser drops before it reads the rest, are not.
    /// </summary>
    /// <param name="address">The address asked for, if any.</param>
    internal static string LocalOrHome(string? address)
    {
        // The framework also takes "~/", which means nothing in a Location header.
        return address?.StartsWith('/') == true && RedirectHttpResult.IsLocalUrl(address)
            ? address
            : HomePath;
    }
}
