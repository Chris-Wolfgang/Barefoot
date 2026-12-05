using Wolfgang.Barefoot.Core.Mail;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// A mail client for tests: it sends nothing and keeps every message it accepted. A test can make
/// it refuse an address.
/// </summary>
public sealed class RecordingSmtpClient : ISmtpClient
{
    private readonly List<OutgoingMail> _sent = [];

    private readonly Dictionary<string, string> _refused = new(StringComparer.OrdinalIgnoreCase);



    /// <summary>The messages that were accepted, in the order sent.</summary>
    public IReadOnlyList<OutgoingMail> Sent => _sent;



    /// <summary>
    /// Makes every message to an address fail from now on.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <param name="error">What the outcome says went wrong.</param>
    public void Refuse(string address, string error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(address);
        ArgumentException.ThrowIfNullOrWhiteSpace(error);

        _refused[address] = error;
    }



    /// <summary>
    /// Runs once, right after the next message has gone out and before the caller hears of it: what
    /// happens between a send and the record of it, such as the call being cancelled.
    /// </summary>
    public Action? AfterNextSend { get; set; }



    /// <inheritdoc />
    public Task<MailOutcome> SendAsync(OutgoingMail mail, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mail);
        cancellationToken.ThrowIfCancellationRequested();

        if (_refused.TryGetValue(mail.ToAddress, out var error))
        {
            return Task.FromResult(MailOutcome.Failed(error));
        }

        _sent.Add(mail);

        var after = AfterNextSend;
        AfterNextSend = null;
        after?.Invoke();

        return Task.FromResult(MailOutcome.Sent);
    }
}
