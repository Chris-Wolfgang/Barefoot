using System.Net;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.Web.Components.Readiness;

namespace Wolfgang.Barefoot.Web.Components.Pages;

/// <summary>
/// Whether the database is online or paused, for the Admin (Barefoot#130; DESIGN §12, Budget and health).
/// </summary>
/// <remarks>
/// The API reads the status from Azure, never from the database, so checking does not wake a paused one
/// (ADR 0001 §5). The page asks once when it opens and again only on <c>Check again</c>: it never polls.
/// Opening a page of the site in a new session still reads the person's row, which wakes the database;
/// a paused one shows when the Admin checks again on a page already open.
/// </remarks>
public sealed partial class DatabaseState
{
    /// <summary>What the page says when the API refuses a person who may not see it.</summary>
    internal const string AdminsOnly = "Only an Admin can see the database's state.";

    private ApiLoad _load = null!;

    private DatabaseStatus? _status;

    private ApiCallException? _failure;



    [Microsoft.AspNetCore.Components.Inject]
    private ApiClient.ApiClient Api { get; set; } = null!;



    /// <summary>The word the page shows for <paramref name="status"/>.</summary>
    internal static string StateText(DatabaseStatus status)
    {
        return status switch
        {
            DatabaseStatus.Online => "Online",
            DatabaseStatus.Paused => "Paused",
            _ => "Not known",
        };
    }



    /// <summary>What <paramref name="status"/> means for the free allowance.</summary>
    internal static string StateDetail(DatabaseStatus status)
    {
        return status switch
        {
            DatabaseStatus.Online => "The database is awake and using its free allowance. Online at an odd hour means a session is holding it awake.",
            DatabaseStatus.Paused => "The database is paused and costs nothing. It wakes when a page or a run next reads it.",
            _ => "Azure did not say. The API may not be set up to ask it (DatabaseStatus:ResourceId), or may not be allowed to read the database.",
        };
    }



    private static string StateClass(DatabaseStatus status)
    {
        return status switch
        {
            DatabaseStatus.Online => "online",
            DatabaseStatus.Paused => "paused",
            _ => "unknown",
        };
    }



    private static string FailureTitle(ApiCallException failure)
    {
        return failure.Status == HttpStatusCode.Forbidden
            ? AdminsOnly
            : "The database's state could not be read.";
    }



    private Task CheckAgainAsync()
    {
        return _load.ReloadAsync();
    }



    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        DatabaseStatus? status = null;
        ApiCallException? failure = null;

        try
        {
            var answer = await Api
                .SystemStatus
                .GetDatabaseStatusAsync(cancellationToken)
                .ConfigureAwait(true);

            status = answer.Status;
        }
        catch (ApiCallException answer) when (IsShownHere(answer))
        {
            failure = answer;
        }

        // The answer may have come in just before a newer check started.
        // Stryker disable once Statement : the client reads the answer with this token, so a newer check stops it first; only an answer that ends between the read and this line gets here, which no test can time.
        cancellationToken.ThrowIfCancellationRequested();
        _status = status;
        _failure = failure;
    }



    private static bool IsShownHere(ApiCallException answer)
    {
        // A 401 means the sign-in is over: the layout sends the person to sign in again.
        return answer.Status != HttpStatusCode.Unauthorized && !ApiLoad.Handles(answer);
    }
}
