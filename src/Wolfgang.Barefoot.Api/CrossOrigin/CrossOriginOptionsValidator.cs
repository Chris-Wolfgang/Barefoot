using Microsoft.Extensions.Options;

namespace Wolfgang.Barefoot.Api.CrossOrigin;

/// <summary>
/// Refuses, when the host starts, a CORS allow-list entry that is not an origin, naming the key and
/// the entry. A browser sends an origin as a scheme, a host and an optional port, so an entry with a
/// path, a trailing slash, a query or a user name would never match and would only hide a mistake.
/// </summary>
internal sealed class CrossOriginOptionsValidator : IValidateOptions<CrossOriginOptions>
{
    public ValidateOptionsResult Validate(string? name, CrossOriginOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = options
            .AllowedOrigins
            .Where(origin => !IsOrigin(origin))
            .Select(origin => $"{CrossOriginOptions.AllowedOriginsKey} holds '{origin}', which is not an origin: an http or https scheme, a host and an optional port, with nothing after them.")
            .ToList();

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }



    private static bool IsOrigin(string? origin)
    {
        return Uri.TryCreate(origin, UriKind.Absolute, out var address)
            && (string.Equals(address.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal) || string.Equals(address.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal))
            && address.UserInfo.Length == 0
            && string.Equals(address.GetLeftPart(UriPartial.Authority), origin, StringComparison.OrdinalIgnoreCase);
    }
}
