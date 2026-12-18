namespace Wolfgang.Barefoot.Api.Mail;

/// <summary>
/// The mail server the API hands mail to (DESIGN §9; Barefoot#111): bootstrap configuration under
/// <see cref="SectionName"/> (docs/SETTINGS.md). With no <see cref="Host"/>, mail goes to the pickup
/// folder (<see cref="MailOptions.PickupFolder"/>) instead. The password is a secret: user-secrets on
/// a developer's machine, a Key Vault reference in Azure, never a file in the repository.
/// </summary>
internal sealed class SmtpOptions
{
    /// <summary>The configuration section of the options.</summary>
    public const string SectionName = "Smtp";

    /// <summary>The configuration key of <see cref="Host"/>.</summary>
    public const string HostKey = SectionName + ":" + nameof(Host);

    /// <summary>The configuration key of <see cref="Port"/>.</summary>
    public const string PortKey = SectionName + ":" + nameof(Port);

    /// <summary>The configuration key of <see cref="TlsMode"/>.</summary>
    public const string TlsModeKey = SectionName + ":" + nameof(TlsMode);

    /// <summary>The configuration key of <see cref="Username"/>.</summary>
    public const string UsernameKey = SectionName + ":" + nameof(Username);

    /// <summary>The configuration key of <see cref="Password"/>.</summary>
    public const string PasswordKey = SectionName + ":" + nameof(Password);



    /// <summary>
    /// The mail server's host name; <see langword="null"/> when the configuration has none, and mail
    /// then goes to the pickup folder.
    /// </summary>
    public string? Host { get; set; }



    /// <summary>The mail server's port: 587, the submission port, unless the configuration says otherwise.</summary>
    public int Port { get; set; } = 587;



    /// <summary>How the connection is encrypted: <see cref="SmtpTlsMode.StartTls"/> unless the configuration says otherwise.</summary>
    public SmtpTlsMode TlsMode { get; set; } = SmtpTlsMode.StartTls;



    /// <summary>The mailbox's user name; <see langword="null"/> for a server that takes mail without a sign-in.</summary>
    public string? Username { get; set; }



    /// <summary>The mailbox's password; set exactly when <see cref="Username"/> is.</summary>
    public string? Password { get; set; }
}
