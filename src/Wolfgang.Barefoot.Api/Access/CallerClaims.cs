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

    /// <summary>The person's display name.</summary>
    public const string Name = "name";

    /// <summary>The person's e-mail address, when the token carries the optional claim.</summary>
    public const string Email = "email";

    /// <summary>The name the person signs in with; for an invited guest, their e-mail address.</summary>
    public const string PreferredUsername = "preferred_username";

    /// <summary>When the token was issued, in seconds since the Unix epoch.</summary>
    public const string IssuedAt = "iat";
}
