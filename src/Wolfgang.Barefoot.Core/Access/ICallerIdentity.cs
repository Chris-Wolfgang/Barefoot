namespace Wolfgang.Barefoot.Core.Access;

/// <summary>
/// What the caller's sign-in says about them besides their id and roles (ADR 0005): the name and
/// address a sign-in stores on their row, so that lists can show who they are. A host that knows
/// its caller implements it beside <see cref="ICaller"/>.
/// </summary>
public interface ICallerIdentity
{
    /// <summary>The caller's display name, or <see langword="null"/> when the sign-in carries none.</summary>
    string? DisplayName { get; }



    /// <summary>The caller's e-mail address, or <see langword="null"/> when the sign-in carries none.</summary>
    string? Email { get; }
}
