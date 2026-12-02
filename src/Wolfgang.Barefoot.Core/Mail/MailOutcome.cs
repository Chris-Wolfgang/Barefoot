namespace Wolfgang.Barefoot.Core.Mail;

/// <summary>
/// How handing one message to the mail server went.
/// </summary>
public sealed record MailOutcome
{
    private MailOutcome(string? error)
    {
        Error = error;
    }



    /// <summary>The message was accepted for delivery.</summary>
    public static MailOutcome Sent { get; } = new(error: null);

    /// <summary>What went wrong, for the Admin; <see langword="null"/> when the message was accepted.</summary>
    public string? Error { get; }

    /// <summary>Whether the message was accepted for delivery.</summary>
    public bool IsSent => Error is null;



    /// <summary>
    /// The outcome of a message that was not accepted.
    /// </summary>
    /// <param name="error">What went wrong, for the Admin.</param>
    public static MailOutcome Failed(string error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);

        return new MailOutcome(error);
    }
}
