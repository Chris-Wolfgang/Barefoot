using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// The row actions of <see cref="Searches"/> (Barefoot#71): activate, deactivate and delete, read from
/// the requests the page sends and from what it says of the answers.
/// </summary>
public sealed class SearchesActionsTests : ShellContext
{
    private static readonly Guid Id = Guid.Parse("3f2a1b0c-9d8e-4f7a-b6c5-d4e3f2a1b0c9");

    private readonly RecordingHttpHandler _handler;

    /// <summary>What the API's list holds now.</summary>
    private SearchResponse[] _listed = [Search(SearchStatus.Active)];

    /// <summary>What the API answers to a change.</summary>
    private Func<HttpResponseMessage> _change = () => Json(Search(SearchStatus.Inactive), ContractsJson.Default.SearchResponse);

    /// <summary>What the API answers to the list, when it is not the list.</summary>
    private Func<HttpRequestMessage, HttpResponseMessage?> _list = _ => null;



    public SearchesActionsTests()
    {
        var clock = TestClock.Create();
        _handler = new RecordingHttpHandler(request => request.Method == HttpMethod.Get ? _list(request) ?? Listed() : _change());

        Services.AddSingleton<TimeProvider>(clock);
        Services.AddScoped(_ => ApiClient.ApiClient.Create(_handler.Client(new Uri("https://api.example.com/")), new FixedTokenProvider("token"), clock));
    }



    [Theory]
    [InlineData(SearchStatus.Active, "Deactivate")]
    [InlineData(SearchStatus.Inactive, "Reactivate")]
    [InlineData(SearchStatus.Draft, "Activate", "Delete draft")]
    public void Render_when_a_search_has_a_status_offers_what_it_allows_by_tooltip_and_by_name(SearchStatus status, params string[] expected)
    {
        _listed = [Search(status)];

        var buttons = Render<Searches>().FindAll(".searches-actions button");

        Assert.Equal(expected, buttons.Select(button => button.GetAttribute("title")));
        Assert.Equal(expected.Select(action => action + " Winter"), buttons.Select(button => button.GetAttribute("aria-label")));
    }



    [Theory]
    [InlineData(SearchStatus.Draft)]
    [InlineData(SearchStatus.Inactive)]
    public void Render_when_a_search_has_run_does_not_offer_to_delete_it(SearchStatus status)
    {
        var run = new SearchLastRunResponse(null, TestClock.DefaultStart, RecentResultStatus.Skipped, null, null);
        _listed = [Search(status) with { LastRun = run }];

        Assert.Empty(Render<Searches>().FindAll(".searches-action-delete"));
    }



    [Fact]
    public void Deactivate_when_clicked_sends_the_version_read_and_shows_the_list_as_it_is_now()
    {
        var page = Render<Searches>();
        _listed = [Search(SearchStatus.Inactive)];

        Action(page, "Deactivate Winter").Click();

        AssertSent(HttpMethod.Post, "/deactivate");
        Assert.Equal("\u201cWinter\u201d is inactive. Its results are kept.", page.Find("[role=status]").TextContent);
        Assert.Equal("Inactive", page.Find("td.searches-status").TextContent.Trim());
        Assert.NotNull(Action(page, "Reactivate Winter"));
        Assert.Equal(3, _handler.Requests.Count);
    }



    [Theory]
    [InlineData(SearchStatus.Inactive, "Reactivate Winter")]
    [InlineData(SearchStatus.Draft, "Activate Winter")]
    public void Activate_when_clicked_sends_the_version_read_and_says_so(SearchStatus status, string button)
    {
        _listed = [Search(status)];
        var page = Render<Searches>();

        Action(page, button).Click();

        AssertSent(HttpMethod.Post, "/activate");
        Assert.Equal("\u201cWinter\u201d is active.", page.Find("[role=status]").TextContent);
    }



    [Fact]
    public void Deactivate_when_the_list_is_narrowed_on_a_later_page_asks_for_the_same_page_again()
    {
        var page = Render<Searches>();
        Button(page, "Active").Click();
        Button(page, "Next").Click();

        Action(page, "Deactivate Winter").Click();

        Assert.Equal("?status=Active&after=n1", LastQuery());
    }



    [Fact]
    public void Deactivate_when_it_empties_a_later_page_shows_the_first_one()
    {
        var page = Render<Searches>();
        Button(page, "Active").Click();
        Button(page, "Next").Click();
        _list = request => request.RequestUri!.Query.Contains("after=", StringComparison.Ordinal) ? Listed([]) : null;

        Action(page, "Deactivate Winter").Click();

        Assert.Equal("?status=Active", LastQuery());
        Assert.NotEmpty(page.FindAll("td"));
    }



    [Fact]
    public void Next_when_clicked_after_a_change_clears_what_was_said_of_it()
    {
        var page = Render<Searches>();
        Action(page, "Deactivate Winter").Click();

        Button(page, "Next").Click();

        Assert.Empty(page.FindAll("[role=status]"));
    }



    [Fact]
    public void Delete_when_clicked_asks_first_by_name_and_sends_nothing()
    {
        _listed = [Search(SearchStatus.Draft)];
        var page = Render<Searches>();

        Action(page, "Delete draft Winter").Click();

        var question = page.Find(".searches-confirm");
        Assert.Equal("Delete \u201cWinter\u201d?", question.GetAttribute("aria-label"));
        Assert.Contains("It cannot be undone.", question.TextContent, StringComparison.Ordinal);
        Assert.Single(_handler.Requests);
        JSInterop.VerifyFocusAsyncInvoke();
    }



    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cancel_when_clicked_or_Escape_pressed_keeps_the_search(bool byKey)
    {
        _listed = [Search(SearchStatus.Draft)];
        var page = Render<Searches>();
        Action(page, "Delete draft Winter").Click();

        page.Find(".searches-confirm").KeyDown(new KeyboardEventArgs { Key = "a" });
        Assert.NotEmpty(page.FindAll(".searches-confirm"));

        if (byKey)
        {
            page.Find(".searches-confirm").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        }
        else
        {
            Button(page, "Cancel").Click();
        }

        Assert.Empty(page.FindAll(".searches-confirm"));
        Assert.Single(_handler.Requests);
        JSInterop.VerifyFocusAsyncInvoke(2);
    }



    [Fact]
    public void Delete_when_confirmed_deletes_the_version_read_and_the_row_goes()
    {
        _listed = [Search(SearchStatus.Draft)];
        _change = () => new HttpResponseMessage(HttpStatusCode.NoContent);
        var page = Render<Searches>();
        Action(page, "Delete draft Winter").Click();
        _listed = [];

        Button(page, "Delete").Click();

        AssertSent(HttpMethod.Delete, "/searches/" + Id);
        Assert.Equal("\u201cWinter\u201d is deleted.", page.Find("[role=status]").TextContent);
        Assert.Empty(page.FindAll("td"));
    }



    [Theory]
    [InlineData(HttpStatusCode.UnprocessableEntity, false)]
    [InlineData(HttpStatusCode.Conflict, false)]
    [InlineData(HttpStatusCode.PreconditionFailed, true)]
    [InlineData(HttpStatusCode.NotFound, true)]
    public void Deactivate_when_refused_shows_the_APIs_words_over_the_same_list(HttpStatusCode status, bool offersReload)
    {
        _change = () => Refusal(status);
        var page = Render<Searches>();

        Action(page, "Deactivate Winter").Click();

        var refused = page.Find("[role=alert]");
        Assert.Contains("\u201cWinter\u201d was not deactivated.", refused.InnerHtml, StringComparison.Ordinal);
        Assert.Equal("The API's own words.", page.Find(".searches-refusal").TextContent);
        Assert.Contains("trace-1", page.Find(".searches-trace").TextContent, StringComparison.Ordinal);
        Assert.NotNull(Action(page, "Deactivate Winter"));
        Assert.Equal(2, _handler.Requests.Count);
        Assert.Equal(offersReload, page.FindAll("fluent-button").Any(button => string.Equals(button.TextContent.Trim(), "Reload", StringComparison.Ordinal)));
    }



    [Fact]
    public void Reload_when_clicked_reads_the_same_page_again_and_clears_the_refusal()
    {
        _change = () => Refusal(HttpStatusCode.PreconditionFailed);
        var page = Render<Searches>();
        Button(page, "Next").Click();
        Action(page, "Deactivate Winter").Click();

        Button(page, "Reload").Click();

        Assert.Equal("?after=n1", LastQuery());
        Assert.Empty(page.FindAll("[role=alert]"));
        Assert.NotEmpty(page.FindAll("td"));
    }



    [Fact]
    public void Deactivate_when_the_answer_is_not_a_problem_shows_its_status()
    {
        _change = () => new HttpResponseMessage(HttpStatusCode.BadRequest);
        var page = Render<Searches>();

        Action(page, "Deactivate Winter").Click();

        Assert.Equal("The API answered 400.", page.Find(".searches-refusal").TextContent);
        Assert.Empty(page.FindAll(".searches-trace"));
    }



    [Fact]
    public void Deactivate_when_the_allowance_is_used_up_shows_that_and_then_that_the_search_was_not_changed()
    {
        var page = Render<Searches>();
        _change = () => Refusal(HttpStatusCode.ServiceUnavailable, "database.quota_exhausted");
        _list = _ => Refusal(HttpStatusCode.ServiceUnavailable, "database.quota_exhausted");

        Action(page, "Deactivate Winter").Click();

        Assert.NotEmpty(page.FindAll(".readiness-allowance-used-up"));

        _list = _ => null;
        Button(page, "Retry").Click();

        Assert.NotEmpty(page.FindAll("td"));
        Assert.Contains("was not deactivated", page.Find("[role=alert]").InnerHtml, StringComparison.Ordinal);
    }



    [Fact]
    public void Deactivate_when_the_list_fails_after_it_says_what_was_done_and_shows_the_failed_state()
    {
        var page = Render<Searches>();
        _list = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError);

        Action(page, "Deactivate Winter").Click();

        Assert.NotEmpty(page.FindAll(".searches-said"));
        Assert.NotEmpty(page.FindAll(".searches-failure"));
        Assert.Empty(page.FindAll("td"));
    }



    [Fact]
    public void Deactivate_when_the_sign_in_is_over_leaves_it_to_the_layout()
    {
        _change = () => new HttpResponseMessage(HttpStatusCode.Unauthorized);
        var page = Render<Searches>();

        var thrown = Assert.Throws<ApiCallException>(() => Action(page, "Deactivate Winter").Click());

        Assert.Equal(HttpStatusCode.Unauthorized, thrown.Status);
    }



    private void AssertSent(HttpMethod method, string pathEnd)
    {
        var sent = _handler.Requests[1];

        Assert.Equal(method, sent.Method);
        Assert.EndsWith(pathEnd, sent.Uri.AbsolutePath, StringComparison.Ordinal);
        Assert.Contains(Id.ToString(), sent.Uri.AbsolutePath, StringComparison.Ordinal);
        Assert.Contains("4", sent.IfMatch, StringComparison.Ordinal);
    }



    private string LastQuery()
    {
        return _handler.Requests[^1].Uri.Query;
    }



    private static IElement Action(IRenderedComponent<Searches> page, string name)
    {
        return page
            .FindAll(".searches-actions button")
            .Single(button => string.Equals(button.GetAttribute("aria-label"), name, StringComparison.Ordinal));
    }



    private static IElement Button(IRenderedComponent<Searches> page, string text)
    {
        return page
            .FindAll("fluent-button")
            .Single(button => string.Equals(button.TextContent.Trim(), text, StringComparison.Ordinal));
    }



    private HttpResponseMessage Listed()
    {
        return Listed(_listed);
    }



    private static HttpResponseMessage Listed(SearchResponse[] searches)
    {
        return Json(new Page<SearchResponse>(searches, "n1", PreviousCursor: null, 0, searches.Length), ContractsJson.Default.PageSearchResponse);
    }



    private static HttpResponseMessage Refusal(HttpStatusCode status, string code = "search.refused")
    {
        var problem = new ProblemResponse("https://example.com/errors", (int)status, "The API's own words.", code, "warning", "trace-1");

        return RecordingHttpHandler.Json(status, JsonSerializer.Serialize(problem, ContractsJson.Default.ProblemResponse));
    }



    private static HttpResponseMessage Json<T>(T body, JsonTypeInfo<T> type)
    {
        return RecordingHttpHandler.Json(HttpStatusCode.OK, JsonSerializer.Serialize(body, type));
    }



    private static SearchResponse Search(SearchStatus status)
    {
        var definition = new SearchDefinition { Name = "Winter", Brand = Brand.Sandals, NightCount = 7, AdultCount = 2, WindowKind = WindowKind.Recurring };

        return new SearchResponse(Id, Guid.NewGuid(), status, 4, definition);
    }
}
