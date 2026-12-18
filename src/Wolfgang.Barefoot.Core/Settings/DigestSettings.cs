using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Extensions.IComparable;

namespace Wolfgang.Barefoot.Core.Settings;

/// <summary>
/// The settings of digests and their recipients (ADR 0011 §10 and §11).
/// </summary>
public static class DigestSettings
{
    /// <summary>
    /// How many extra recipients one owner's address book may hold (ADR 0006 §2). Adding one more
    /// is refused.
    /// </summary>
    public static readonly SettingKey<int> MaxRecipientsPerOwner = new
    (
        "digest.max_recipients_per_owner",
        5,
        "How many extra recipients one person's address book may hold.",
        value => value.IsInRange(0, 20) ? null : "An address book holds between 0 and 20 recipients."
    );



    /// <summary>
    /// The name mail from Barefoot shows as its sender (ADR 0011 §11; Barefoot#111): the product
    /// name until one is chosen (ADR 0009). The address it goes with is bootstrap configuration.
    /// </summary>
    public static readonly SettingKey<string> SenderDisplayName = new
    (
        "digest.sender_display_name",
        "Barefoot Vacation",
        "The name mail from Barefoot shows as its sender.",
        value => string.IsNullOrWhiteSpace(value) ? "The sender's name cannot be blank." : null
    );
}
