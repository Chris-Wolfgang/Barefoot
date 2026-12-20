namespace Wolfgang.Barefoot.Web.Access;

/// <summary>
/// How the web host signs people in, read from <c>Auth:Mode</c>: the same key and the same names as the
/// API's, so one value serves both hosts.
/// </summary>
internal enum WebSignInMode
{
    /// <summary>Nobody signs in, and the web host sends the API no token. The default.</summary>
    None,

    /// <summary>
    /// As <see cref="None"/> for the web host, which sends no token: the API's own <c>Local</c> mode signs
    /// every call in. Only a Development environment may use it.
    /// </summary>
    Local,

    /// <summary>
    /// Every page needs a person signed in with Entra (OIDC, ADR 0005); the web host acquires the
    /// API token for that person on the server and sends it with each call.
    /// </summary>
    Entra,
}
