using Microsoft.Extensions.Options;

namespace Wolfgang.Barefoot.Api.Mail;

/// <summary>
/// Refuses <see cref="SmtpOptions"/> no mail server could be reached with, naming each key (Barefoot#137:
/// every options section is validated at start-up). It runs when the host starts. With no host there is
/// nothing to check: mail goes to the pickup folder. With a host, the sender address
/// (<see cref="MailOptions.FromAddress"/>) must be set too: a mail server takes no message without one.
/// </summary>
internal sealed class SmtpOptionsValidator : IValidateOptions<SmtpOptions>
{
    private const int HighestPort = 65535;

    private readonly IOptions<MailOptions> _mail;



    /// <summary>
    /// Makes the validator.
    /// </summary>
    /// <param name="mail">The mail options, for the sender address.</param>
    public SmtpOptionsValidator(IOptions<MailOptions> mail)
    {
        ArgumentNullException.ThrowIfNull(mail);

        _mail = mail;
    }



    public ValidateOptionsResult Validate(string? name, SmtpOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.Host is null)
        {
            return ValidateOptionsResult.Success;
        }

        var failures = Problems(options, _mail.Value.FromAddress).ToList();

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }



    private static IEnumerable<string> Problems(SmtpOptions options, string? fromAddress)
    {
        if (string.IsNullOrWhiteSpace(options.Host))
        {
            yield return $"{SmtpOptions.HostKey} is blank.";
        }

        if (fromAddress is null)
        {
            yield return $"{MailOptions.FromAddressKey} is not set; a mail server takes no message without the address it is from.";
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
