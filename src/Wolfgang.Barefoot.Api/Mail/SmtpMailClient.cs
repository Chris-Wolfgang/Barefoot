using System.Net.Sockets;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using Wolfgang.Barefoot.Core.Mail;
using IMailClient = Wolfgang.Barefoot.Core.Mail.ISmtpClient;

namespace Wolfgang.Barefoot.Api.Mail;

/// <summary>
/// Hands each message to the mail server of <see cref="SmtpOptions"/> over SMTP (DESIGN §9; Barefoot#111),
/// with MailKit, each from <see cref="MailOptions.FromAddress"/>. One connection per message: connect, sign in when a user name is set, send, quit. A
/// message the server refuses, a server that cannot be reached, or any other failure short of cancellation
/// is a failed outcome; nothing is logged,
/// so no address or body reaches a log (Barefoot#106).
/// </summary>
internal sealed class SmtpMailClient : IMailClient
{
    private readonly IOptions<SmtpOptions> _options;

    private readonly IOptions<MailOptions> _mail;

    private readonly TimeProvider _clock;



    /// <summary>
    /// Makes the client.
    /// </summary>
    /// <param name="options">The mail server.</param>
    /// <param name="mail">The address every message is from (<see cref="MailOptions.FromAddress"/>).</param>
    /// <param name="clock">The clock, for each message's date.</param>
    public SmtpMailClient(IOptions<SmtpOptions> options, IOptions<MailOptions> mail, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(mail);
        ArgumentNullException.ThrowIfNull(clock);

        _options = options;
        _mail = mail;
        _clock = clock;
    }



    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">
    /// The configuration names no sender address, or no mail server.
    /// </exception>
    public async Task<MailOutcome> SendAsync(OutgoingMail mail, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mail);

        var fromAddress = _mail.Value.FromAddress;

        if (string.IsNullOrWhiteSpace(fromAddress))
        {
            throw new InvalidOperationException($"{MailOptions.FromAddressKey} is not set, so no mail can be handed to a mail server.");
        }

        var message = Message(mail, _clock.GetUtcNow(), fromAddress);

        if (message is null)
        {
            return MailOutcome.Failed("The address is not one e-mail address a mail server can take.");
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        return await DeliverAsync(message, cancellationToken).ConfigureAwait(false);
    }



    /// <summary>
    /// The message as MailKit sends it: from the sender address, shown with the message's sender
    /// name when it has one, to the one address, with the subject, the date, and a plain-text part
    /// and an HTML part as alternatives. MimeKit encodes the name and the subject. <see langword="null"/>
    /// when the address is not exactly one mailbox.
    /// </summary>
    /// <param name="mail">The message.</param>
    /// <param name="date">When it is handed over.</param>
    /// <param name="fromAddress">The sender's address (<see cref="MailOptions.FromAddress"/>).</param>
    internal static MimeMessage? Message(OutgoingMail mail, DateTimeOffset date, string fromAddress)
    {
        if (!MailboxAddress.TryParse(mail.ToAddress, out var to))
        {
            return null;
        }

        var body = new BodyBuilder
        {
            TextBody = mail.TextBody,
            HtmlBody = mail.HtmlBody,
        };

        var message = new MimeMessage
        {
            Subject = mail.Subject,
            Date = date,
            Body = body.ToMessageBody(),
        };

        var senderName = string.IsNullOrWhiteSpace(mail.SenderDisplayName) ? null : mail.SenderDisplayName;

        message.From.Add(new MailboxAddress(senderName, fromAddress));
        message.To.Add(to);

        return message;
    }



    /// <summary>
    /// Sends a message that is already built over one connection to the mail server.
    /// </summary>
    /// <param name="message">The message, with its sender.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="InvalidOperationException">The configuration names no mail server.</exception>
    private async Task<MailOutcome> DeliverAsync(MimeMessage message, CancellationToken cancellationToken)
    {
        var options = _options.Value;

        if (string.IsNullOrWhiteSpace(options.Host))
        {
            throw new InvalidOperationException($"{SmtpOptions.HostKey} is not set, so no mail can be handed over.");
        }

        using var client = new SmtpClient();

        try
        {
            // Stryker disable once Boolean : which context the rest resumes on (ConfigureAwait) changes nothing a test can see.
            await client.ConnectAsync(options.Host, options.Port, SocketOptions(options.TlsMode), cancellationToken).ConfigureAwait(false);

            if (options.Username is not null)
            {
                // Stryker disable once Boolean : which context the rest resumes on (ConfigureAwait) changes nothing a test can see.
                await client.AuthenticateAsync(options.Username, options.Password ?? string.Empty, cancellationToken).ConfigureAwait(false);
            }

            // Stryker disable once Boolean : which context the rest resumes on (ConfigureAwait) changes nothing a test can see.
            await client.SendAsync(new SendRequest(message), cancellationToken).ConfigureAwait(false);
        }
        catch (SmtpCommandException exception)
        {
            return MailOutcome.Failed($"The mail server refused the message: {(int)exception.StatusCode} {exception.StatusCode}.");
        }
        catch (AuthenticationException)
        {
            return MailOutcome.Failed($"The mail server refused the sign-in of {SmtpOptions.UsernameKey}.");
        }
        catch (Exception exception) when (exception is IOException or SocketException or SmtpProtocolException or SslHandshakeException)
        {
            return MailOutcome.Failed($"The mail server could not be reached: {exception.Message}");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Anything else MailKit throws (no STARTTLS or no AUTH offered, a sign-in the server wants
            // before MAIL FROM, a time-out) is this one message failing too, never the whole send
            // (Barefoot#881). The type and MailKit's own text name the cause without the password.
            return MailOutcome.Failed($"The mail server could not take the message: {exception.GetType().Name}: {exception.Message}");
        }

        // The server has taken the message, so it is sent whatever happens to the connection now (MailKit
        // ignores a QUIT that is not answered); saying otherwise would send it again.
        // Stryker disable once Boolean,Statement : whether QUIT is sent before the socket closes, and which context the rest resumes on, change nothing the caller can see.
        await client.DisconnectAsync(quit: true, cancellationToken).ConfigureAwait(false);

        return MailOutcome.Sent;
    }



    /// <summary>The MailKit option of each <see cref="SmtpTlsMode"/>.</summary>
    internal static SecureSocketOptions SocketOptions(SmtpTlsMode mode)
    {
        return mode switch
        {
            SmtpTlsMode.SslOnConnect => SecureSocketOptions.SslOnConnect,
            SmtpTlsMode.None => SecureSocketOptions.None,
            _ => SecureSocketOptions.StartTls,
        };
    }
}
