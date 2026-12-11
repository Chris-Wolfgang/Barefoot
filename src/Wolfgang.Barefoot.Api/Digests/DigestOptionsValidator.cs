using Microsoft.Extensions.Options;

namespace Wolfgang.Barefoot.Api.Digests;

/// <summary>
/// Refuses <see cref="DigestOptions"/> a digest cannot be made with, naming each key that is wrong.
/// It runs when the host starts. A web UI address that is not set is not refused here: no digest
/// is made until a run completes a search, and <see cref="WebUiDigestLinks"/> names the key then.
/// </summary>
internal sealed class DigestOptionsValidator : IValidateOptions<DigestOptions>
{
    public ValidateOptionsResult Validate(string? name, DigestOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();

        if (options.WebUiBaseUrl is { } address && !IsWebAddress(address))
        {
            failures.Add($"{DigestOptions.WebUiBaseUrlKey} is not an absolute http or https address.");
        }

        if (string.IsNullOrWhiteSpace(options.ProductName))
        {
            failures.Add($"{DigestOptions.ProductNameKey} is blank.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }



    private static bool IsWebAddress(Uri address)
    {
        return address.IsAbsoluteUri
            && (string.Equals(address.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal) || string.Equals(address.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal));
    }
}
