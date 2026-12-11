namespace Wolfgang.Barefoot.Api.Mail;

/// <summary>
/// How the API hands mail over (DESIGN §9; ADR 0006): bootstrap configuration under
/// <see cref="SectionName"/> (docs/SETTINGS.md). For now the only way is a pickup folder, for local
/// runs; a mail server comes with Barefoot#111.
/// </summary>
internal sealed class MailOptions
{
    /// <summary>The configuration section of the options.</summary>
    public const string SectionName = "Mail";

    /// <summary>The configuration key of <see cref="PickupFolder"/>.</summary>
    public const string PickupFolderKey = SectionName + ":" + nameof(PickupFolder);



    /// <summary>
    /// The folder each message is written to as an <c>.eml</c> file instead of being mailed;
    /// <see langword="null"/> when the configuration has none.
    /// </summary>
    public string? PickupFolder { get; set; }
}
