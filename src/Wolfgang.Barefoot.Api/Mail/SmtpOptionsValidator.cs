using Microsoft.Extensions.Options;

namespace Wolfgang.Barefoot.Api.Mail;

/// <summary>
/// Refuses <see cref="SmtpOptions"/> no mail server could be reached with, naming each key (Barefoot#137:
/// every options section is validated at start-up). It runs when the host starts. With no host there is
/// nothing to check: mail goes to the pickup folder.
/// </summary>
internal sealed class SmtpOptionsValidator : IValidateOptions<SmtpOptions>
{
    private const int HighestPort = 65535;



    public ValidateOptionsResult Validate(string? name, SmtpOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.Host is null)
        {
            return ValidateOptionsResult.Success;
        }

        var failures = Problems(options).ToList();

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }



    private static IEnumerable<string> Problems(SmtpOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Host))
        {
            yield return $"{SmtpOptions.HostKey} is blank.";
        }

        if (options.Port is < 1 or > HighestPort)
        {
            yield return $"{SmtpOptions.PortKey} is {options.Port}; a port is from 1 to {HighestPort}.";
        }

        if (!Enum.IsDefined(options.TlsMode))
        {
            yield return $"{SmtpOptions.TlsModeKey} is not StartTls, SslOnConnect or None.";
        }

        if (options.Username is null != options.Password is null)
        {
            yield return $"{SmtpOptions.UsernameKey} and {SmtpOptions.PasswordKey} are set together or not at all.";
        }
        else if (options.Username is not null && options.TlsMode == SmtpTlsMode.None)
        {
            yield return $"{SmtpOptions.TlsModeKey} is None, which would send the password in the clear; use StartTls or SslOnConnect.";
        }
    }
}
