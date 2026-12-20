using Microsoft.Extensions.Options;

namespace Wolfgang.Barefoot.Web.ApiAccess;

/// <summary>
/// Refuses, when the host starts, an API address that is missing or is not an absolute http or https
/// address with no query and no fragment, naming the key. The web host has nothing to show without
/// the API, so a missing address stops it rather than failing on the first page.
/// </summary>
internal sealed class ApiOptionsValidator : IValidateOptions<ApiOptions>
{
    public ValidateOptionsResult Validate(string? name, ApiOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var address = options.BaseUrl;
        if (address is null)
        {
            return ValidateOptionsResult.Fail($"{ApiOptions.BaseUrlKey} is not set. Set it to the API's address, such as https://api.example.com/.");
        }

        var isAddress = address.IsAbsoluteUri
            && (string.Equals(address.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal) || string.Equals(address.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal))
            && address.Query.Length == 0
            && address.Fragment.Length == 0;

        return isAddress
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail($"{ApiOptions.BaseUrlKey} is '{address.OriginalString}', which is not an absolute http or https address with no query and no fragment.");
    }
}
