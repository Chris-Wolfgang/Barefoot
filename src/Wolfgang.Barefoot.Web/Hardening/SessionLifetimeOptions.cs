namespace Wolfgang.Barefoot.Web.Hardening;

/// <summary>
/// How long a signed-in session of the web host lasts (ADR 0005, Hardening): bootstrap configuration
/// under <see cref="SectionName"/> (ADR 0011 §6; docs/SETTINGS.md), not registry settings, because
/// the web host applies them before anyone is signed in and only a signed-in Admin can read the
/// registry.
/// </summary>
internal sealed class SessionLifetimeOptions
{
    /// <summary>The configuration section of the options.</summary>
    public const string SectionName = "Session";

    /// <summary>The configuration key of <see cref="AbsoluteHours"/>.</summary>
    public const string AbsoluteHoursKey = SectionName + ":" + nameof(AbsoluteHours);

    /// <summary>The configuration key of <see cref="IdleMinutes"/>.</summary>
    public const string IdleMinutesKey = SectionName + ":" + nameof(IdleMinutes);



    /// <summary>
    /// How many hours a session lasts from sign-in, however busy the user is; 8 by default. At
    /// least 1.
    /// </summary>
    public int AbsoluteHours { get; set; } = 8;



    /// <summary>
    /// How many minutes a session lasts without its person using the site; 30 by default. A page left open
    /// is signed out too. At least 1, and no longer than <see cref="AbsoluteHours"/>.
    /// </summary>
    public int IdleMinutes { get; set; } = 30;



    /// <summary><see cref="AbsoluteHours"/> as a span.</summary>
    public TimeSpan Absolute => TimeSpan.FromHours(AbsoluteHours);



    /// <summary><see cref="IdleMinutes"/> as a span.</summary>
    public TimeSpan Idle => TimeSpan.FromMinutes(IdleMinutes);
}
