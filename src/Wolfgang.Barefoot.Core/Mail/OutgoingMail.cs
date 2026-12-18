namespace Wolfgang.Barefoot.Core.Mail;

/// <summary>
/// One message to one address (DESIGN §9: one message per recipient, never CC or BCC across
/// users). The address it is from is the mail client's own setting; the name shown with that
/// address comes with the message (<c>digest.sender_display_name</c>; Barefoot#111).
/// </summary>
/// <param name="ToAddress">The address the message goes to.</param>
/// <param name="Subject">The subject line.</param>
/// <param name="HtmlBody">The HTML part.</param>
/// <param name="TextBody">The plain-text part, which is always present.</param>
/// <param name="SenderDisplayName">
/// The name shown with the sender's address; <see langword="null"/> for the bare address.
/// </param>
public sealed record OutgoingMail
(
    string ToAddress,
    string Subject,
    string HtmlBody,
    string TextBody,
    string? SenderDisplayName = null
);
