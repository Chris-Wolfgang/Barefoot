using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace Wolfgang.Barefoot.Api.Mail;

/// <summary>
/// Refuses <see cref="MailOptions"/> no mail could be handed over with, naming the key (Barefoot#137:
/// every options section is validated at start-up). It runs when the host starts. A pickup folder
/// that is not set is not refused here: a host that mails nothing needs none, and
/// <see cref="PickupFolderMailClient"/> names the key when a message is handed over. A sender address
/// that is set must be one bare address (Barefoot#111), so nothing but the address reaches the
/// <c>From</c> line.
/// </summary>
internal sealed class MailOptionsValidator : IValidateOptions<MailOptions>
{
    public ValidateOptionsResult Validate(string? name, MailOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new[] { FolderProblem(options.PickupFolder), AddressProblem(options.FromAddress) }
            .OfType<string>()
            .ToList();

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }



    private static string? FolderProblem(string? folder)
    {
        return folder switch
        {
            null => null,
            _ when string.IsNullOrWhiteSpace(folder) => $"{MailOptions.PickupFolderKey} is blank.",
            _ when folder.IndexOfAny(Path.GetInvalidPathChars()) >= 0 => $"{MailOptions.PickupFolderKey} holds a character no path may hold.",
            _ => null,
        };
    }



    private static string? AddressProblem(string? address)
    {
        return address switch
        {
            null => null,
            _ when IsBareAddress(address) => null,
            _ => $"{MailOptions.FromAddressKey} is not one e-mail address with nothing else around it.",
        };
    }



    private static bool IsBareAddress(string text)
    {
        return !text.Any(char.IsWhiteSpace)
            && MailAddress.TryCreate(text, out var parsed)
            && string.Equals(parsed.Address, text, StringComparison.Ordinal);
    }
}
