namespace Wolfgang.Barefoot.Api.Access;

/// <summary>
/// How the API signs a request in, read from <c>Auth:Mode</c> (docs/plans/api-foundation.md,
/// decision A).
/// </summary>
internal enum SignInMode
{
    /// <summary>Nobody is signed in: an endpoint that needs a caller answers <c>401</c>. The default.</summary>
    None,

    /// <summary>
    /// Every request is signed in as <see cref="Core.Access.UnassignedCaller"/>, an Admin, until Entra
    /// is connected. Only a Development environment may use it.
    /// </summary>
    Local,
}
