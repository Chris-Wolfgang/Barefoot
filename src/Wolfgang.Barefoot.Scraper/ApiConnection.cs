using System.CommandLine;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Core.SystemStatus;

namespace Wolfgang.Barefoot.Scraper;

/// <summary>
/// How a verb of <c>bf-scraper</c> reaches the API: the address from the configuration, the HTTP client made
/// on it, and the clock the client's retries wait on. Every verb that calls the API runs through
/// <see cref="RunAsync"/>, which checks the API's contract revision first (ADR 0007, ADR 0010 §8).
/// </summary>
/// <param name="baseUrl">The API's address, or <see langword="null"/> when the configuration does not set it.</param>
/// <param name="connect">Makes the HTTP client whose base address is the API's address.</param>
/// <param name="clock">Times the waits before a failed call is sent again.</param>
internal sealed class ApiConnection(Uri? baseUrl, Func<Uri, HttpClient> connect, TimeProvider clock)
{
    /// <summary>What a verb that calls the API says when the configuration does not name the API.</summary>
    internal static readonly string NotSet =
        $"{ScraperConfiguration.BaseUrlKey} is not set. Set it to the API's address, such as https://api.example.com/.";



    /// <summary>
    /// Connects to the API, checks that it serves this build's contract revision, and runs
    /// <paramref name="verb"/>. A failure of the API or of reaching it, from the check or from the
    /// verb, is one line on the error stream and the exit code <see cref="ApiExitCodes"/> gives it;
    /// any other exception is left to the host.
    /// </summary>
    /// <param name="streams">Where the verb writes its output and its errors.</param>
    /// <param name="verb">The verb's work, which returns its exit code.</param>
    /// <param name="cancellationToken">Stops the calls.</param>
    /// <returns>
    /// <see cref="ExitCode.Usage"/> when the API's address is not set; <see cref="ExitCode.VersionMismatch"/>
    /// when the API serves another revision; otherwise the verb's exit code or the API failure's.
    /// </returns>
    public async Task<int> RunAsync
    (
        InvocationConfiguration streams,
        Func<ApiClient.ApiClient, CancellationToken, Task<int>> verb,
        CancellationToken cancellationToken
    )
    {
        if (baseUrl is null)
        {
            await streams
                .Error
                .WriteLineAsync(NotSet)
                .ConfigureAwait(false);

            return (int)ExitCode.Usage;
        }

        using var http = connect(baseUrl);
        var api = ApiClient.ApiClient.Create(http, NoSignIn.Instance, clock);

        try
        {
            await api
                .EnsureCompatibleAsync(cancellationToken)
                .ConfigureAwait(false);

            return await verb(api, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception failure) when (ApiExitCodes.Of(failure) is { } code)
        {
            await streams
                .Error
                .WriteLineAsync(MessageOf(failure, code))
                .ConfigureAwait(false);

            return (int)code;
        }
    }



    /// <summary>
    /// The line a failure of the API is reported with. A used-up free allowance is the sentence of
    /// ADR 0001 §3, naming the instant of the answer's <c>Retry-After</c> header, or, when the answer
    /// named none, the first of the next month by this tool's clock; any other failure is its message.
    /// </summary>
    private string MessageOf(Exception failure, ExitCode code)
    {
        if (code != ExitCode.QuotaExhausted)
        {
            return failure.Message;
        }

        // ApiExitCodes gives QuotaExhausted only for an ApiCallException.
        var resetsAt = ((ApiCallException)failure).RetryAt ?? FreeAllowance.ResetsAtUtc(clock.GetUtcNow());

        return FreeAllowance.UsedUp(resetsAt, clock.LocalTimeZone);
    }
}
