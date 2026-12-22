using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Pages;
using Wolfgang.Barefoot.Web.Tests.Unit.Components.Editing;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// A bUnit context for <see cref="SearchEditor"/> over an API that holds three resorts, three departure
/// airports and one search, and keeps what it is sent.
/// </summary>
public abstract class EditorContext : ShellContext
{
    /// <summary>The search the API holds.</summary>
    protected static readonly Guid SearchId = Guid.NewGuid();



    /// <summary>Registers an API client over a network that answers as <see cref="Answer"/> does.</summary>
    protected EditorContext()
    {
        Handler = new RecordingHttpHandler(request => Override?.Invoke(request) ?? Answer(request));
        Search = new SearchResponse(SearchId, Guid.NewGuid(), SearchStatus.Draft, 5, EditorData.Stored);

        Services.AddSingleton<TimeProvider>(Clock);
        Services.AddScoped(_ => ApiClient.ApiClient.Create(Handler.Client(new Uri("https://api.example.com/")), new FixedTokenProvider("token"), Clock));
    }



    /// <summary>The clock of the page and of the API client.</summary>
    protected FakeTimeProvider Clock { get; } = TestClock.Create();



    /// <summary>What was asked of the API.</summary>
    protected RecordingHttpHandler Handler { get; }



    /// <summary>The search as the API holds it now.</summary>
    protected SearchResponse Search { get; set; }



    /// <summary>Answers in place of the API when it gives an answer.</summary>
    protected Func<HttpRequestMessage, HttpResponseMessage?>? Override { get; set; }



    /// <summary>The address the page is at.</summary>
    protected NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();



    /// <summary>The changes sent, without the reads.</summary>
    protected IReadOnlyList<RecordedRequest> Changes => Handler
        .Requests
        .Where(request => request.Method != HttpMethod.Get)
        .ToList();



    /// <summary>The definition of the last change that carried one.</summary>
    protected SearchDefinition LastSent => JsonSerializer.Deserialize
    (
        Changes.Last(request => request.Body is not null).Body!,
        ContractsJson.Default.SearchDefinition
    )!;



    /// <summary>Shows the editor for a new search, at its address.</summary>
    protected IRenderedComponent<SearchEditor> RenderNew()
    {
        Navigation.NavigateTo("/searches/new");

        return Render<SearchEditor>();
    }



    /// <summary>Shows the editor for the search the API holds, at its address.</summary>
    protected IRenderedComponent<SearchEditor> RenderStored()
    {
        Navigation.NavigateTo("/searches/" + SearchId.ToString());

        return Render<SearchEditor>(parameters => parameters.Add(page => page.Id, SearchId));
    }



    /// <summary>A refusal of the API.</summary>
    protected static HttpResponseMessage Refusal(HttpStatusCode status, string code, string detail = "The API's own words.")
    {
        return Json(new ProblemResponse("https://example.com/errors", (int)status, detail, code, "warning", "trace-1"), ContractsJson.Default.ProblemResponse, status);
    }



    /// <summary>An answer that carries a record.</summary>
    protected static HttpResponseMessage Json<T>(T record, JsonTypeInfo<T> type, HttpStatusCode status = HttpStatusCode.OK)
    {
        return RecordingHttpHandler.Json(status, JsonSerializer.Serialize(record, type));
    }



    private HttpResponseMessage Answer(HttpRequestMessage request)
    {
        var path = request.RequestUri!.AbsolutePath;

        if (path.EndsWith("/resorts", StringComparison.Ordinal))
        {
            return Json(new Page<ResortResponse>(EditorData.Resorts, NextCursor: null, PreviousCursor: null, 0, EditorData.Resorts.Count), ContractsJson.Default.PageResortResponse);
        }

        if (path.EndsWith("/airports", StringComparison.Ordinal))
        {
            return Json(new Page<AirportResponse>(EditorData.Airports, NextCursor: null, PreviousCursor: null, 0, EditorData.Airports.Count), ContractsJson.Default.PageAirportResponse);
        }

        if (path.EndsWith("/vocabulary", StringComparison.Ordinal))
        {
            return Json(new Page<VocabularyValueResponse>([], NextCursor: null, PreviousCursor: null, 0, 0), ContractsJson.Default.PageVocabularyValueResponse);
        }

        if (path.EndsWith("/users/me", StringComparison.Ordinal))
        {
            return Json(Person(), ContractsJson.Default.UserResponse);
        }

        if (request.Method != HttpMethod.Get)
        {
            Change(path);
        }

        return Json(Search, ContractsJson.Default.SearchResponse);
    }



    /// <summary>Stores what was sent, as the API does: a new version, and the name trimmed.</summary>
    private void Change(string path)
    {
        Search = path.EndsWith("/activate", StringComparison.Ordinal)
            ? Search with { Status = SearchStatus.Active, Version = Search.Version + 1 }
            : Search with { Version = Search.Version + 1, Definition = LastSent with { Name = LastSent.Name.Trim() } };
    }



    private static UserResponse Person()
    {
        return new UserResponse
        (
            Guid.NewGuid(), "Alice", "alice@example.com", UserRole.Editor, 0, 10, DateTimeOffset.UnixEpoch, 1, DateTimeOffset.UnixEpoch,
            CanOwnSearch: true, TimeZoneId: null, DefaultAdultCount: 3, DefaultChildCount: 2, DefaultInfantCount: 1, SessionsValidAfterUtc: null, 1
        );
    }
}
