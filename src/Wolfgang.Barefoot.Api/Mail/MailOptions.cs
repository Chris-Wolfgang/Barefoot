namespace Wolfgang.Barefoot.Api.Mail;

/// <summary>
/// How the API hands mail over (DESIGN §9; ADR 0006): bootstrap configuration under
/// <see cref="SectionName"/> (docs/SETTINGS.md): the sender address, and the pickup folder used for
/// local runs when no mail server (<see cref="SmtpOptions"/>) is set.
/// </summary>
internal sealed class MailOptions
{
    /// <summary>The configuration section of the options.</summary>
    public const string SectionName = "Mail";

    /// <summary>The configuration key of <see cref="PickupFolder"/>.</summary>
    public const string PickupFolderKey = SectionName + ":" + nameof(PickupFolder);

    /// <summary>The configuration key of <see cref="FromAddress"/>.</summary>
    public const string FromAddressKey = SectionName + ":" + nameof(FromAddress);



    /// <summary>
    /// The folder each message is written to as an <c>.eml</c> file instead of being mailed;
    /// <see langword="null"/> when the configuration has none.
    /// </summary>
    public string? PickupFolder { get; set; }



    /// <summary>
    /// The address every message is from: a dedicated mailbox, not a person's own (Barefoot#111).
    /// The name shown with it is the setting <c>digest.sender_display_name</c>.
    /// <see langword="null"/> when the configuration has none; the pickup folder then writes no
    /// sender.
    /// </summary>
    public string? FromAddress { get; set; }
}
