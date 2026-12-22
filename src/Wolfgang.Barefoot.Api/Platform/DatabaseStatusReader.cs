using System.Net.Http.Headers;
using System.Text.Json;
using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Contracts.SystemStatus;

namespace Wolfgang.Barefoot.Api.Platform;

/// <summary>
/// Reads whether the database is awake from Azure Resource Manager: the <c>status</c> of the database
/// resource (ADR 0001 §5, DESIGN §12). It never opens a connection to the database, so asking does not
/// wake a paused one; only the API's managed identity needs <i>Reader</i> on the database.
/// </summary>
/// <remarks>
/// Any status other than <c>Online</c> or <c>Paused</c>, such as <c>Resuming</c>, and any failure to ask
/// is <see cref="DatabaseStatus.NotSet"/>; a failure is logged as a warning with what went wrong.
/// </remarks>
/// <param name="http">Sends the request to Resource Manager.</param>
/// <param name="credential">Gets the API's token for Resource Manager.</param>
/// <param name="options">Which database to ask about.</param>
/// <param name="log">Where a failure to ask is written.</param>
internal sealed class DatabaseStatusReader
(
    HttpClient http,
    TokenCredential credential,
    IOptions<DatabaseStatusOptions> options,
    ILogger log
)
{
    /// <summary>The scope of a token for Resource Manager.</summary>
    internal const string Scope = "https://management.azure.com/.default";

    /// <summary>The version of the Resource Manager API of a database it asks for.</summary>
    internal const string ApiVersion = "2021-11-01";

    /// <summary>Where Resource Manager answers.</summary>
    internal static readonly Uri ManagementRoot = new("https://management.azure.com/");



    /// <summary>
    /// Whether the database is online or paused; <see cref="DatabaseStatus.NotSet"/> when no database
    /// is set up or Resource Manager did not say.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    public async Task<DatabaseStatus> ReadAsync(CancellationToken cancellationToken)
    {
        var resourceId = options.Value.ResourceId;
        if (string.IsNullOrWhiteSpace(resourceId))
        {
            return DatabaseStatus.NotSet;
        }

        try
        {
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            return await AskAsync(resourceId, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception failure) when (IsFailureToAsk(failure, cancellationToken))
        {
            log.LogWarning(failure, "The database's status could not be read from Azure Resource Manager.");

            return DatabaseStatus.NotSet;
        }
    }



    /// <summary>The status named by a Resource Manager answer for a database.</summary>
    /// <param name="database">The answer's body.</param>
    internal static DatabaseStatus StatusOf(JsonElement database)
    {
        var status = database.ValueKind == JsonValueKind.Object
            && database.TryGetProperty("properties", out var properties)
            && properties.ValueKind == JsonValueKind.Object
            && properties.TryGetProperty("status", out var value)
            && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;

        return status switch
        {
            "Online" => DatabaseStatus.Online,
            "Paused" => DatabaseStatus.Paused,
            _ => DatabaseStatus.NotSet,
        };
    }



    private async Task<DatabaseStatus> AskAsync(string resourceId, CancellationToken cancellationToken)
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var token = await credential
            .GetTokenAsync(new TokenRequestContext([Scope]), cancellationToken)
            .ConfigureAwait(false);

        var address = new Uri(ManagementRoot, resourceId.TrimStart('/') + "?api-version=" + ApiVersion);
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        using var response = await http
            .SendAsync(request, cancellationToken)
            .ConfigureAwait(false);

        response.EnsureSuccessStatusCode();

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var body = await response
            .Content
            .ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await using (body.ConfigureAwait(false))
        {
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            using var database = await JsonDocument
                .ParseAsync(body, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            return StatusOf(database.RootElement);
        }
    }



    /// <summary>
    /// Whether <paramref name="failure"/> means Resource Manager could not be asked, rather than that the
    /// caller stopped the call.
    /// </summary>
    private static bool IsFailureToAsk(Exception failure, CancellationToken cancellationToken)
    {
        return failure switch
        {
            OperationCanceledException => !cancellationToken.IsCancellationRequested,
            _ => failure is HttpRequestException or JsonException or AuthenticationFailedException,
        };
    }
}
