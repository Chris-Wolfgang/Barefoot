namespace Wolfgang.Barefoot.Core.Mail;

/// <summary>
/// Hands messages to a mail server (DESIGN §9). There is one implementation per way of sending:
/// a mailbox over SMTP, a transactional provider, or a file sink for local runs.
/// </summary>
public interface ISmtpClient
{
    /// <summary>
    /// Sends one message. A message the server did not accept is an outcome, not an exception:
    /// the caller records it and goes on with the next message.
    /// </summary>
    /// <param name="mail">The message.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<MailOutcome> SendAsync(OutgoingMail mail, CancellationToken cancellationToken);
}
