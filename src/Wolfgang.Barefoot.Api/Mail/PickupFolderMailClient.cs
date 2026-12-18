using System.Globalization;
using System.Text;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Core.Mail;

namespace Wolfgang.Barefoot.Api.Mail;

/// <summary>
/// The file sink of DESIGN §9: writes each message to <see cref="MailOptions.PickupFolder"/> as an
/// <c>.eml</c> file a mail program can open, instead of mailing it. For local runs. One file per
/// message, so one per recipient; nothing is logged.
/// </summary>
internal sealed class PickupFolderMailClient : ISmtpClient
{
    private const string Boundary = "barefoot-alternative";

    private readonly IOptions<MailOptions> _options;

    private readonly TimeProvider _clock;



    /// <summary>
    /// Makes the client.
    /// </summary>
    /// <param name="options">Where the messages go.</param>
    /// <param name="clock">The clock, for each message's date and file name.</param>
    public PickupFolderMailClient(IOptions<MailOptions> options, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(clock);

        _options = options;
        _clock = clock;
    }



    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The configuration names no pickup folder.</exception>
    public async Task<MailOutcome> SendAsync(OutgoingMail mail, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mail);

        var folder = _options.Value.PickupFolder;

        if (string.IsNullOrWhiteSpace(folder))
        {
            throw new InvalidOperationException($"{MailOptions.PickupFolderKey} is not set, so no mail can be handed over.");
        }

        var now = _clock.GetUtcNow();
        var path = Path.Combine(folder, $"{now:yyyyMMdd'T'HHmmssfffffff'Z'}-{Guid.CreateVersion7(now):N}.eml");

        try
        {
            Directory.CreateDirectory(folder);

            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            await File
                .WriteAllTextAsync(path, Message(mail, now, _options.Value.FromAddress), Encoding.ASCII, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return MailOutcome.Failed($"The message could not be written to the pickup folder: {exception.Message}");
        }

        return MailOutcome.Sent;
    }



    /// <summary>
    /// The message in MIME: the plain-text part, then the HTML part, each in base64 UTF-8 so any
    /// character survives, and the subject as an encoded word. With a sender address, a <c>From</c>
    /// line comes first, the sender's name, when the message has one, as an encoded word too.
    /// </summary>
    /// <param name="mail">The message.</param>
    /// <param name="date">When it is handed over.</param>
    /// <param name="fromAddress">
    /// The sender's address (<see cref="MailOptions.FromAddress"/>); <see langword="null"/> for no
    /// <c>From</c> line.
    /// </param>
    internal static string Message(OutgoingMail mail, DateTimeOffset date, string? fromAddress = null)
    {
        var message = new StringBuilder();

        AppendFrom(message, fromAddress, mail.SenderDisplayName);

        message
            .Append("To: ").Append(mail.ToAddress).Append("\r\n")
            .Append("Subject: =?utf-8?B?").Append(Base64(mail.Subject)).Append("?=\r\n")
            .Append("Date: ").Append(date.ToString("r", CultureInfo.InvariantCulture)).Append("\r\n")
            .Append("MIME-Version: 1.0\r\n")
            .Append("Content-Type: multipart/alternative; boundary=\"").Append(Boundary).Append("\"\r\n")
            .Append("\r\n");

        AppendPart(message, "text/plain", mail.TextBody);
        AppendPart(message, "text/html", mail.HtmlBody);

        return message
            .Append("--").Append(Boundary).Append("--\r\n")
            .ToString();
    }



    private static void AppendFrom(StringBuilder message, string? fromAddress, string? displayName)
    {
        if (fromAddress is null)
        {
            return;
        }

        message.Append("From: ");

        if (!string.IsNullOrWhiteSpace(displayName))
        {
            message.Append("=?utf-8?B?").Append(Base64(displayName)).Append("?= ");
        }

        message
            .Append('<').Append(fromAddress).Append(">\r\n");
    }



    private static void AppendPart(StringBuilder message, string mediaType, string body)
    {
        message
            .Append("--").Append(Boundary).Append("\r\n")
            .Append("Content-Type: ").Append(mediaType).Append("; charset=utf-8\r\n")
            .Append("Content-Transfer-Encoding: base64\r\n")
            .Append("\r\n")
            .Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(body), Base64FormattingOptions.InsertLineBreaks))
            .Append("\r\n");
    }



    private static string Base64(string text)
    {
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
    }
}
