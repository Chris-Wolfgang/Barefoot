using Microsoft.Extensions.Options;

namespace Wolfgang.Barefoot.Web.Hardening;

/// <summary>
/// Refuses, when the host starts, a session lifetime below one unit or an idle lifetime longer than
/// the absolute one, naming the key. A session that ends before it starts, or an idle limit that can
/// never be reached, would only hide a mistake.
/// </summary>
internal sealed class SessionLifetimeOptionsValidator : IValidateOptions<SessionLifetimeOptions>
{
    public ValidateOptionsResult Validate(string? name, SessionLifetimeOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();

        if (options.AbsoluteHours < 1)
        {
            failures.Add($"{SessionLifetimeOptions.AbsoluteHoursKey} is {options.AbsoluteHours}; it must be at least 1.");
        }

        if (options.IdleMinutes < 1)
        {
            failures.Add($"{SessionLifetimeOptions.IdleMinutesKey} is {options.IdleMinutes}; it must be at least 1.");
        }
        else if (options.Idle > options.Absolute)
        {
            failures.Add($"{SessionLifetimeOptions.IdleMinutesKey} is {options.IdleMinutes}, longer than {SessionLifetimeOptions.AbsoluteHoursKey} ({options.AbsoluteHours} hours).");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
