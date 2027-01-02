using System.IO.Pipelines;
using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// The toolbar of <see cref="Searches"/>: filter by status, find by text and sort, read from the
/// requests the page sends (Barefoot#73).
/// </summary>
public sealed class SearchesFindTests : ShellContext
{
    private readonly RecordingHttpHandler _handler;

    /// <summary>What the API answers now; a test changes it as it goes.</summary>
    private Func<HttpResponseMessage> _answer = () => List("Spring");



    public SearchesFindTests()
    {
        var clock = TestClock.Create();
        _handler = new RecordingHttpHandler(_ => _answer());

        Services.AddSingleton<TimeProvider>(clock);
        Services.AddScoped(_ => ApiClient.ApiClient.Create(_handler.Client(new Uri("https://api.example.com/")), new FixedTokenProvider("token"), clock));
    }



    [Fact]
    public void Render_when_shown_first_asks_for_everything_and_labels_the_controls()
    {
        var page = Render<Searches>();

        Assert.Equal("", LastQuery());
        Assert.Equal("All", page.Find("[aria-pressed=true]").TextContent.Trim());
        Assert.Equal(3, page.FindAll("[aria-pressed=false]").Count);
        Assert.Equal("Status", page.Find("[role=group]").GetAttribute("aria-label"));
        Assert.Equal("Find by name, resort or airport", page.FindComponent<FluentTextInput>().Instance.Label);
        Assert.Equal("Sort", page.FindComponent<FluentSelect<string, string>>().Instance.Label);
        Assert.Contains("Name, A to Z", page.Markup, StringComparison.Ordinal);
        Assert.Contains("Name, Z to A", page.Markup, StringComparison.Ordinal);
    }



    [Theory]
    [InlineData("Active")]
    [InlineData("Draft")]
    [InlineData("Inactive")]
    public void Status_when_clicked_narrows_the_list_and_all_shows_everything_again(string status)
    {
        var page = Render<Searches>();

        Button(page, status).Click();

        Assert.Equal("?status=" + status, LastQuery());
        Assert.Equal(status, page.Find("[aria-pressed=true]").TextContent.Trim());

        Button(page, "All").Click();

        Assert.Equal("", LastQuery());
        Assert.Equal("All", page.Find("[aria-pressed=true]").TextContent.Trim());
    }



    [Fact]
    public void Find_when_typed_asks_only_once_it_is_submitted()
    {
        var page = Render<Searches>();

        Type(page, " Saint Lucia ");

        Assert.Single(_handler.Requests);

        page.Find("form").Submit();

        Assert.Equal("?find=Saint%20Lucia", LastQuery());
        Assert.Equal(2, _handler.Requests.Count);
        Assert.Equal("submit", Button(page, "Find").GetAttribute("type"));
    }



    [Fact]
    public void Find_when_the_text_is_blank_asks_for_everything()
    {
        var page = Render<Searches>();
        Type(page, "PHL");
        page.Find("form").Submit();

        Type(page, "  ");
        page.Find("form").Submit();

        Assert.Equal("", LastQuery());
    }



    [Fact]
    public async Task Sort_when_changed_asks_for_the_order_and_back_for_the_default()
    {
        var page = Render<Searches>();

        await SortAsync(page, "-name");

        Assert.Equal("?sort=-name", LastQuery());
        Assert.Equal("-name", page.FindComponent<FluentSelect<string, string>>().Instance.Value);

        await SortAsync(page, "name");

        Assert.Equal("", LastQuery());
    }



    [Fact]
    public async Task Next_when_the_list_is_narrowed_keeps_the_filter_the_text_and_the_sort()
    {
        var page = Render<Searches>();
        Button(page, "Draft").Click();
        Type(page, "PHL");
        page.Find("form").Submit();
        await SortAsync(page, "-name");

        Assert.Equal("?status=Draft&find=PHL&sort=-name", LastQuery());

        Button(page, "Next").Click();

        Assert.Equal("?status=Draft&find=PHL&after=n1&sort=-name", LastQuery());

        Button(page, "Previous").Click();

        Assert.Equal("?status=Draft&find=PHL&before=p1&sort=-name", LastQuery());
    }



    [Fact]
    public void Status_when_clicked_on_a_later_page_returns_to_the_first()
    {
        var page = Render<Searches>();
        Button(page, "Next").Click();
        Assert.Equal("?after=n1", LastQuery());

        Button(page, "Active").Click();

        Assert.Equal("?status=Active", LastQuery());
    }



    [Fact]
    public void Retry_when_a_narrowed_list_failed_asks_the_same_again()
    {
        var page = Render<Searches>();
        _answer = () => new HttpResponseMessage(HttpStatusCode.InternalServerError);
        Button(page, "Active").Click();
        Assert.NotEmpty(page.FindAll(".searches-failure"));

        _answer = () => List("Spring");
        Button(page, "Retry").Click();

        Assert.Equal("?status=Active", LastQuery());
        Assert.Contains("Spring", Cells(page));
    }



    [Fact]
    public void Clear_when_nothing_matches_shows_everything_again()
    {
        var page = Render<Searches>();
        _answer = () => List();
        Type(page, "nowhere");
        Button(page, "Active").Click();

        Assert.Equal("?status=Active&find=nowhere", LastQuery());
        Assert.Equal("No searches match this filter.", page.Find(".searches-no-match").TextContent);
        Assert.Empty(page.FindAll(".searches-empty"));

        _answer = () => List("Spring");
        Button(page, "Clear the filter").Click();

        Assert.Equal("", LastQuery());
        Assert.Contains("Spring", Cells(page));
        Assert.True(string.IsNullOrEmpty(page.FindComponent<FluentTextInput>().Instance.Value));
        Assert.Empty(page.FindAll(".searches-no-match"));
    }



    [Fact]
    public async Task Status_when_clicked_before_the_last_answer_came_shows_only_the_newer_one()
    {
        var older = new Pipe();
        _answer = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(older.Reader.AsStream()) };
        var page = Render<Searches>();
        Assert.Equal("Loading your searches\u2026", page.Find("[role=status]").TextContent);

        _answer = () => List("Newer");
        Button(page, "Active").Click();
        page.WaitForAssertion(() => Assert.Contains("Newer", Cells(page)));

        await older.Writer.WriteAsync(Bytes("Older"), CancellationToken.None);
        await older.Writer.CompleteAsync();

        for (var turn = 0; turn < 5; turn++)
        {
            await page.InvokeAsync(() => { });
        }

        Assert.Contains("Newer", Cells(page));
        Assert.DoesNotContain("Older", Cells(page));
        Assert.Empty(page.FindAll("[role=status]"));
    }



    private string LastQuery()
    {
        return _handler.Requests[^1].Uri.Query;
    }



    private static void Type(IRenderedComponent<Searches> page, string text)
    {
        page.Find("fluent-text-input").Change(text);
    }



    private static Task SortAsync(IRenderedComponent<Searches> page, string sort)
    {
        return page.InvokeAsync(() => page.FindComponent<FluentSelect<string, string>>().Instance.ValueChanged.InvokeAsync(sort));
    }



    private static List<string> Cells(IRenderedComponent<Searches> page)
    {
        return page
            .FindAll("td, td.searches-name a")
            .Select(cell => cell.TextContent.Trim())
            .ToList();
    }



    private static AngleSharp.Dom.IElement Button(IRenderedComponent<Searches> page, string text)
    {
        return page
            .FindAll("fluent-button")
            .Single(button => string.Equals(button.TextContent.Trim(), text, StringComparison.Ordinal));
    }



    private static HttpResponseMessage List(params string[] names)
    {
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Bytes(names)) };
    }



    private static byte[] Bytes(params string[] names)
    {
        var items = names
            .Select(name => new SearchDefinition { Name = name, Brand = Brand.Sandals, NightCount = 7, AdultCount = 2, WindowKind = WindowKind.Recurring })
            .Select(definition => new SearchResponse(Guid.NewGuid(), Guid.NewGuid(), SearchStatus.Active, 1, definition))
            .ToList();

        return JsonSerializer.SerializeToUtf8Bytes(new Page<SearchResponse>(items, "n1", "p1", 0, items.Count), ContractsJson.Default.PageSearchResponse);
    }
}
