namespace Wolfgang.Barefoot.Api.Tests.Unit.Access;

/// <summary>
/// The Entra sign-in test classes, run one after the other: Microsoft.Identity.Web hands the logger of
/// the API that configured it last to the token handlers of the whole process, so a class running
/// alongside could leave the logger of an API it has disposed (on Windows, the event log) in the way of
/// another class's token checks.
/// </summary>
[CollectionDefinition(Name)]
public sealed class EntraSignInCollection
{
    /// <summary>The name both classes give <see cref="CollectionAttribute"/>.</summary>
    public const string Name = "Entra sign-in";
}
