using System.IO.Pipelines;
using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="Searches"/> while the API has not answered a change yet: it says what it is doing, takes
/// one change at a time, and lets the change end when the person has moved on (Barefoot#71).
/// </summary>
public sealed class SearchesPendingChangeTests : ShellContext
{
    private static readonly SearchDefinition Winter = new() { Name = "Winter", Brand = Brand.Sandals, NightCount = 7, AdultCount = 2, WindowKind = WindowKind.Recurring };

    private readonly Pipe _pending = new();

    private readonly RecordingHttpHandler _handler;



    public SearchesPendingChangeTests()
    {
        var clock = TestClock.Create();
        _handler = new RecordingHttpHandler
        (
            request => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = request.Method == HttpMethod.Get ? new ByteArrayContent(List()) : new StreamContent(_pending.Reader.AsStream()),
            }
        );

        Services.AddSingleton<TimeProvider>(clock);
        Services.AddScoped(_ => ApiClient.ApiClient.Create(_handler.Client(new Uri("https://api.example.com/")), new FixedTokenProvider("token"), clock));
    }



    [Fact]
    public async Task Deactivate_when_clicked_twice_is_sent_once_and_says_so_until_it_is_answered()
    {
        var page = Render<Searches>();

        page.Find(".searches-action").Click();
        page.Find(".searches-action").Click();

        Assert.Equal("Deactivating \u201cWinter\u201d\u2026", page.Find("[role=status]").TextContent);
        Assert.NotEmpty(page.FindAll("td"));
        Assert.Equal(2, _handler.Requests.Count);

        await AnswerAsync();

        page.WaitForAssertion(() => Assert.Equal("\u201cWinter\u201d is inactive. Its results are kept.", page.Find("[role=status]").TextContent));
        page.WaitForAssertion(() => Assert.Equal(3, _handler.Requests.Count));
    }



    [Fact]
    public async Task Next_when_clicked_during_a_change_shows_that_page_and_refreshes_it_after()
    {
        var page = Render<Searches>();
        page.Find(".searches-action").Click();

        page
            .FindAll("fluent-button")
            .Single(button => string.Equals(button.TextContent.Trim(), "Next", StringComparison.Ordinal))
            .Click();
        await AnswerAsync();

        page.WaitForAssertion(() => Assert.Equal(["", "", "?after=n1", "?after=n1"], _handler.Requests.Select(request => request.Uri.Query)));
    }



    [Fact]
    public async Task Dispose_when_a_change_is_being_made_lets_it_end_without_asking_for_the_list()
    {
        var page = Render<Searches>();
        var actions = page.FindComponent<SearchRowActions>().Instance;
        var change = page.InvokeAsync(() => actions.OnChange.InvokeAsync(SearchChange.Deactivate(actions.Search)));

        await DisposeComponentsAsync();
        await AnswerAsync();
        await change;

        Assert.Equal(2, _handler.Requests.Count);
    }



    private async Task AnswerAsync()
    {
        var changed = new SearchResponse(Guid.NewGuid(), Guid.NewGuid(), SearchStatus.Inactive, 2, Winter);

        await _pending.Writer.WriteAsync(JsonSerializer.SerializeToUtf8Bytes(changed, ContractsJson.Default.SearchResponse), CancellationToken.None);
        await _pending.Writer.CompleteAsync();
    }



    private static byte[] List()
    {
        var search = new SearchResponse(Guid.Empty, Guid.Empty, SearchStatus.Active, 1, Winter);

        return JsonSerializer.SerializeToUtf8Bytes(new Page<SearchResponse>([search], "n1", PreviousCursor: null, 0, 2), ContractsJson.Default.PageSearchResponse);
    }
}
