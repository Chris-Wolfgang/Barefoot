namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// One message <see cref="InProcessSmtpServer"/> took.
/// </summary>
/// <param name="Sender">The envelope sender, as the client wrote it after <c>MAIL FROM:</c>.</param>
/// <param name="Recipients">Each envelope recipient, as the client wrote it after <c>RCPT TO:</c>.</param>
/// <param name="SignIn">The <c>AUTH PLAIN</c> credentials, decoded; <see langword="null"/> when the client did not sign in.</param>
/// <param name="Data">The message as it was sent, with the dot-stuffing taken off and lines ended by CRLF.</param>
public sealed record ReceivedSmtpMessage
(
    string Sender,
    IReadOnlyList<string> Recipients,
    string? SignIn,
    string Data
);
