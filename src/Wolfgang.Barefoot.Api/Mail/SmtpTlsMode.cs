namespace Wolfgang.Barefoot.Api.Mail;

/// <summary>
/// How the connection to the mail server is encrypted (<see cref="SmtpOptions.TlsMode"/>). There is no
/// "when available" mode: a server that stops offering TLS is refused, not spoken to in the clear.
/// </summary>
internal enum SmtpTlsMode
{
    /// <summary>The connection starts in the clear and must switch to TLS (STARTTLS) before anything is sent; port 587.</summary>
    StartTls,

    /// <summary>The connection is TLS from the first byte; port 465.</summary>
    SslOnConnect,

    /// <summary>No encryption, for a relay on the same machine or network. Refused with a sign-in.</summary>
    None,
}
