namespace Wolfgang.Barefoot.Api.Access;

/// <summary>
/// The claim types the API reads the caller from: the names an Entra token carries them under
/// (ADR 0005), which the local sign-in uses too.
/// </summary>
internal static class CallerClaims
{
    /// <summary>The object id of the person, a <see cref="Guid"/>.</summary>
    public const string ObjectId = "oid";

    /// <summary>One app role the caller holds; a caller holding several has one claim each.</summary>
    public const string Role = "roles";
}
