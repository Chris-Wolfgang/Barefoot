using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Pages;
using Wolfgang.Barefoot.Web.Components.Readiness;
using Wolfgang.Barefoot.Web.Tests.Unit.Access;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// The <see cref="Results"/> page over an API that answers each address with what a test gives it: two
/// searches, each with two runs, and a page of room options.
/// </summary>
public abstract class ResultsContext : ShellContext
{
    protected static readonly Guid Spring = Guid.Parse("95000000-0000-4000-8000-000000000001");

    protected static readonly Guid Autumn = Guid.Parse("95000000-0000-4000-8000-000000000002");

    protected static readonly Guid Latest = Guid.Parse("95000000-0000-4000-8000-000000000011");

    protected static readonly Guid Earlier = Guid.Parse("95000000-0000-4000-8000-000000000012");

    private readonly RecordingHttpHandler _handler;



    /// <summary>Registers a client that answers from <see cref="Answer"/>, for a browser in New York.</summary>
    protected ResultsContext()
    {
        var clock = TestClock.Create();
        Answer = Healthy;
        _handler = new RecordingHttpHandler(request => Answer(Path(request.RequestUri!)));

        Services.AddSingleton<TimeProvider>(clock);
        Services.AddScoped(_ => ApiClient.ApiClient.Create(_handler.Client(new Uri("https://api.example.com/")), new FixedTokenProvider("token"), clock));

        JSInterop
            .SetupModule(BrowserTimeZone.Module)
            .Setup<string?>(BrowserTimeZone.Function)
            .SetResult("America/New_York");
    }



    /// <summary>What the API answers an address with; a test changes it as it goes.</summary>
    protected Func<string, HttpResponseMessage> Answer { get; set; }



    /// <summary>The searches the person has.</summary>
    protected List<SearchResponse> Searches { get; } = [Search(Spring, "Spring"), Search(Autumn, "Autumn")];



    /// <summary>The runs of every search, the latest first.</summary>
    protected List<ResultRunResponse> Runs { get; } =
    [
        new(Latest, new DateTimeOffset(2026, 11, 4, 11, 12, 0, TimeSpan.Zero), RunStatus.Complete),
        new(Earlier, new DateTimeOffset(2026, 11, 1, 10, 10, 0, TimeSpan.Zero), RunStatus.Incomplete),
    ];



    /// <summary>The resorts that were offline on every run.</summary>
    protected List<string> OfflineResorts { get; } = [];



    /// <summary>The page of rows every run answers with.</summary>
    protected Page<ResultRowResponse> Rows { get; set; } = new([Option("Beachfront Room", 4918m)], NextCursor: null, PreviousCursor: null, 0, 1);



    /// <summary>The path and query of every request so far, in order.</summary>
    protected IReadOnlyList<string> Asked => _handler.Requests.Select(request => Path(request.Uri)).ToList();



    /// <summary>The answer of an API where nothing is wrong.</summary>
    protected HttpResponseMessage Healthy(string path)
    {
        return path switch
        {
            "users/me" => ApiAnswers.Recorded(),
            _ when path.StartsWith("searches?", StringComparison.Ordinal) => Json(Whole(Searches), ContractsJson.Default.PageSearchResponse),
            _ when path.Contains("/runs?", StringComparison.Ordinal) => Json(Whole(Runs), ContractsJson.Default.PageResultRunResponse),
            _ when path.EndsWith("/summary", StringComparison.Ordinal) => Json(new ResultSummaryResponse(1, 1, null, null, null, null, OfflineResorts), ContractsJson.Default.ResultSummaryResponse),
            _ => Json(Rows, ContractsJson.Default.PageResultRowResponse),
        };
    }



    /// <summary>Opens the page at an address, as a link does.</summary>
    protected IRenderedComponent<Results> Open(Guid? searchId, string? run = null)
    {
        Services
            .GetRequiredService<NavigationManager>()
            .NavigateTo(run is null ? "results" : "results?run=" + run);

        return Render<Results>(parameters => parameters.Add(page => page.SearchId, searchId));
    }



    /// <summary>The address the page went to, from the site's root.</summary>
    protected string Address()
    {
        var navigation = Services.GetRequiredService<NavigationManager>();

        return navigation.ToBaseRelativePath(navigation.Uri);
    }



    protected static Task ChooseAsync<TOption>(IRenderedComponent<Results> page, string label, string? value)
    {
        var picker = Picker<TOption>(page, label);

        return page.InvokeAsync(() => picker.ValueChanged.InvokeAsync(value));
    }



    protected static FluentSelect<TOption, string> Picker<TOption>(IRenderedComponent<Results> page, string label)
    {
        return page
            .FindComponents<FluentSelect<TOption, string>>()
            .Select(picker => picker.Instance)
            .Single(picker => string.Equals(picker.Label, label, StringComparison.Ordinal));
    }



    protected static IElement Button(IRenderedComponent<Results> page, string text)
    {
        return page
            .FindAll("fluent-button")
            .Single(button => string.Equals(button.TextContent.Trim(), text, StringComparison.Ordinal));
    }



    /// <summary>The text of each cell of each row, one space between its parts.</summary>
    protected static List<string> RowTexts(IRenderedComponent<Results> page)
    {
        return page
            .FindAll("tbody tr")
            .Select(row => string.Join(" | ", row.Children.Select(TextOf)))
            .ToList();
    }



    protected static ResultRowResponse Option(string roomName, decimal roomAmount)
    {
        return new ResultRowResponse
        (
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Grande St. Lucian",
            new DateOnly(2027, 2, 24),
            7,
            "BF",
            roomName,
            "Club",
            "Beachfront",
            roomAmount,
            RegularAmount: null,
            Promotion: null,
            Flights: [],
            roomAmount,
            ChangeAmount: null,
            IsNew: false,
            MatchesFilters: true
        );
    }



    protected static HttpResponseMessage Problem(HttpStatusCode status, string code, string detail)
    {
        var problem = new ProblemResponse("about:blank", (int)status, detail, code, "warning", "trace-1");

        return Json(problem, ContractsJson.Default.ProblemResponse, status);
    }



    protected static SearchResponse Search(Guid id, string name)
    {
        var definition = new SearchDefinition { Name = name, Brand = Brand.Sandals, NightCount = 7, AdultCount = 2, WindowKind = WindowKind.Recurring };

        return new SearchResponse(id, Guid.NewGuid(), SearchStatus.Active, 1, definition);
    }



    protected static HttpResponseMessage Json<T>(T record, JsonTypeInfo<T> type, HttpStatusCode status = HttpStatusCode.OK)
    {
        return RecordingHttpHandler.Json(status, JsonSerializer.Serialize(record, type));
    }



    private static string TextOf(IElement cell)
    {
        var parts = cell
            .Descendants<IText>()
            .Select(text => text.Data.Trim())
            .Where(text => text.Length > 0);

        return string.Join(' ', parts);
    }



    private static Page<T> Whole<T>(IReadOnlyList<T> items)
    {
        return new Page<T>(items, NextCursor: null, PreviousCursor: null, 0, items.Count);
    }



    private static string Path(Uri address)
    {
        return address.PathAndQuery[(address.PathAndQuery.IndexOf("/v0/", StringComparison.Ordinal) + "/v0/".Length)..];
    }
}
