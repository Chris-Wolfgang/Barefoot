using Microsoft.Extensions.Options;

namespace Wolfgang.Barefoot.Api.Mail;

/// <summary>
/// Refuses <see cref="MailOptions"/> no mail could be handed over with, naming the key (Barefoot#137:
/// every options section is validated at start-up). It runs when the host starts. A pickup folder
/// that is not set is not refused here: a host that mails nothing needs none, and
/// <see cref="PickupFolderMailClient"/> names the key when a message is handed over.
/// </summary>
internal sealed class MailOptionsValidator : IValidateOptions<MailOptions>
{
    public ValidateOptionsResult Validate(string? name, MailOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return options.PickupFolder switch
        {
            null => ValidateOptionsResult.Success,
            { } folder when string.IsNullOrWhiteSpace(folder) =>
                ValidateOptionsResult.Fail($"{MailOptions.PickupFolderKey} is blank."),
            { } folder when folder.IndexOfAny(Path.GetInvalidPathChars()) >= 0 =>
                ValidateOptionsResult.Fail($"{MailOptions.PickupFolderKey} holds a character no path may hold."),
            _ => ValidateOptionsResult.Success,
        };
    }
}
