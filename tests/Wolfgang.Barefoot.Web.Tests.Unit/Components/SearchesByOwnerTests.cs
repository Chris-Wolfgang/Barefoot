using System.Net;
using System.Text.Json;
using AngleSharp.Dom;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Access;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="Searches"/> for an Admin, who sees every owner's searches: an owner filter, and the list
/// grouped by owner, one section per person read only once it is opened (Barefoot#577).
/// </summary>
public sealed class SearchesByOwnerTests : ShellContext
{
    private static readonly Guid Kim = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid Pat = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly RecordingHttpHandler _handler;

    private readonly TermsAcceptance _terms;

    /// <summary>The role the API says the person holds.</summary>
    private UserRole _role = UserRole.Admin;

    /// <summary>What the API answers a list of searches with; a test changes it as it goes.</summary>
    private Func<HttpRequestMessage, HttpResponseMessage> _searches = Searches;



    public SearchesByOwnerTests()
    {
        var clock = TestClock.Create();
        _handler = new RecordingHttpHandler(Answer);
        var api = ApiClient.ApiClient.Create(_handler.Client(new Uri("https://api.example.com/")), new FixedTokenProvider("token"), clock);
        _terms = new TermsAcceptance(api);

        Services.AddSingleton<TimeProvider>(clock);
        Services.AddSingleton(api);
        Services.AddSingleton(_terms);
    }



    [Fact]
    public async Task Render_when_an_admin_opens_the_page_reads_the_owners_once_and_names_them_under_their_searches()
    {
        var page = await ShowAsync();

        Assert.Equal(["/api/v0/users/me", "/api/v0/users", "/api/v0/searches"], _handler.Requests.Select(request => request.Uri.AbsolutePath));
        Assert.Contains(Stays(page), stay => stay.EndsWith(SearchRowText.Separator + "Kim Ito", StringComparison.Ordinal));
        Assert.Contains(Stays(page), stay => stay.EndsWith(SearchRowText.Separator + "Pat Lee", StringComparison.Ordinal));
        Assert.Equal("Owner", OwnerSelect(page).Instance.Label);
        Assert.Equal("Group by owner", page.FindComponent<FluentCheckbox>().Instance.Label);
        Assert.Contains("All owners", page.Markup, StringComparison.Ordinal);

        Button(page, "Active").Click();

        Assert.Single(_handler.Requests, request => string.Equals(request.Uri.AbsolutePath, "/api/v0/users", StringComparison.Ordinal));
    }



    [Fact]
    public async Task Render_when_the_person_is_not_an_admin_asks_only_for_the_searches()
    {
        _role = UserRole.Editor;

        var page = await ShowAsync();

        Assert.Equal(["/api/v0/users/me", "/api/v0/searches"], _handler.Requests.Select(request => request.Uri.AbsolutePath));
        Assert.Single(page.FindComponents<FluentSelect<string, string>>());
        Assert.Empty(page.FindComponents<FluentCheckbox>());
        Assert.DoesNotContain(Stays(page), stay => stay.Contains("Kim Ito", StringComparison.Ordinal));
    }



    [Fact]
    public async Task Owner_when_one_is_chosen_narrows_the_list_to_them_and_all_owners_widens_it_again()
    {
        var page = await ShowAsync();

        await ChooseAsync(page, Kim.ToString());

        Assert.Equal("?ownerId=" + Kim, LastQuery());
        Assert.Equal(Kim.ToString(), OwnerSelect(page).Instance.Value);
        Assert.Contains("Kim Ito", page.FindAll("fluent-option").Select(option => option.TextContent.Trim()));

        Button(page, "Draft").Click();

        Assert.Equal("?status=Draft&ownerId=" + Kim, LastQuery());

        await ChooseAsync(page, "all");

        Assert.Equal("?status=Draft", LastQuery());
        Assert.Equal("all", OwnerSelect(page).Instance.Value);
    }



    [Fact]
    public async Task Clear_when_an_owner_has_no_match_shows_every_owner_again()
    {
        var page = await ShowAsync();
        _searches = _ => List();
        await ChooseAsync(page, Pat.ToString());
        Assert.Equal("No searches match this filter.", page.Find(".searches-no-match").TextContent);

        _searches = Searches;
        Button(page, "Clear the filter").Click();

        Assert.Equal("", LastQuery());
    }



    [Fact]
    public async Task Group_when_turned_on_shows_a_section_per_owner_and_asks_nothing_until_one_is_opened()
    {
        var page = await ShowAsync();

        await GroupAsync(page, isGrouped: true);

        Assert.Equal(3, _handler.Requests.Count);
        Assert.Equal(["Kim Ito", "Pat Lee"], page.FindAll("section h2").Select(heading => heading.TextContent));
        Assert.Empty(page.FindAll("table"));

        Click(Section(page, "Kim Ito"), "Show searches");

        page.WaitForAssertion(() => Assert.Equal("?ownerId=" + Kim, LastQuery()));
        Assert.Equal(4, _handler.Requests.Count);
        Assert.Equal("true", Section(page, "Kim Ito").QuerySelector("[aria-expanded]")!.GetAttribute("aria-expanded"));
        Assert.Contains("Kim's trip", Section(page, "Kim Ito").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("Pat's trip", page.Markup, StringComparison.Ordinal);

        Click(Section(page, "Kim Ito"), "Hide searches");

        Assert.Equal(4, _handler.Requests.Count);
        Assert.Empty(page.FindAll("table"));
        Assert.Equal("false", Section(page, "Kim Ito").QuerySelector("[aria-expanded]")!.GetAttribute("aria-expanded"));
    }



    [Fact]
    public async Task Group_when_a_section_pages_reads_only_its_owner_and_an_emptied_page_gives_way_to_the_first()
    {
        var page = await ShowAsync();
        await GroupAsync(page, isGrouped: true);
        Click(Section(page, "Kim Ito"), "Show searches");

        Click(Section(page, "Kim Ito"), "Next");

        page.WaitForAssertion(() => Assert.Equal("?ownerId=" + Kim + "&after=n1", LastQuery()));
        Assert.Equal("Next page of Kim Ito's searches", Section(page, "Kim Ito").QuerySelectorAll("fluent-button")[^1].GetAttribute("aria-label"));

        Click(Section(page, "Kim Ito"), "Previous");

        page.WaitForAssertion(() => Assert.Equal("?ownerId=" + Kim + "&before=p1", LastQuery()));

        _searches = request => request.RequestUri!.Query.Contains("after", StringComparison.Ordinal) ? List() : Searches(request);
        Click(Section(page, "Kim Ito"), "Next");

        page.WaitForAssertion(() => Assert.Equal("?ownerId=" + Kim, LastQuery()));
        Assert.Contains("Kim's trip", Section(page, "Kim Ito").TextContent, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Group_when_the_toolbar_changes_reads_only_the_open_sections_again_under_it()
    {
        var page = await ShowAsync();
        await GroupAsync(page, isGrouped: true);
        Click(Section(page, "Kim Ito"), "Show searches");
        Click(Section(page, "Kim Ito"), "Next");
        page.WaitForAssertion(() => Assert.Equal("?ownerId=" + Kim + "&after=n1", LastQuery()));
        var before = _handler.Requests.Count;

        Button(page, "Active").Click();

        page.WaitForAssertion(() => Assert.Equal("?status=Active&ownerId=" + Kim, LastQuery()));
        Assert.Equal(before + 1, _handler.Requests.Count);

        await page.InvokeAsync(() => page.FindComponents<FluentSelect<string, string>>()[0].Instance.ValueChanged.InvokeAsync("-name"));

        page.WaitForAssertion(() => Assert.Equal("?status=Active&ownerId=" + Kim + "&sort=-name", LastQuery()));
        Assert.Equal(before + 2, _handler.Requests.Count);
    }



    [Fact]
    public async Task Group_when_an_owner_is_chosen_shows_only_their_section_and_turned_off_reads_the_list_again()
    {
        var page = await ShowAsync();
        await GroupAsync(page, isGrouped: true);

        await ChooseAsync(page, Pat.ToString());

        Assert.Equal(["Pat Lee"], page.FindAll("section h2").Select(heading => heading.TextContent));
        Assert.Equal(3, _handler.Requests.Count);

        await GroupAsync(page, isGrouped: false);

        Assert.Equal("?ownerId=" + Pat, LastQuery());
        Assert.Empty(page.FindAll("section"));
        Assert.Contains("Pat's trip", page.Find("table").TextContent, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Group_when_a_row_of_a_section_is_changed_reads_that_section_again_and_no_other()
    {
        var page = await ShowAsync();
        await GroupAsync(page, isGrouped: true);
        Click(Section(page, "Kim Ito"), "Show searches");
        Click(Section(page, "Pat Lee"), "Show searches");
        page.WaitForAssertion(() => Assert.Equal("?ownerId=" + Pat, LastQuery()));
        var before = _handler.Requests.Count;

        Section(page, "Kim Ito").QuerySelector("button[aria-label=\"Deactivate Kim's trip\"]")!.Click();

        page.WaitForAssertion(() => Assert.Equal(before + 2, _handler.Requests.Count));
        Assert.EndsWith("/deactivate", _handler.Requests[before].Uri.AbsolutePath, StringComparison.Ordinal);
        Assert.Equal("?ownerId=" + Kim, LastQuery());
        Assert.Equal("\u201cKim's trip\u201d is inactive. Its results are kept.", page.Find(".searches-said").TextContent);
    }



    [Fact]
    public async Task Group_when_a_section_fails_shows_why_in_it_and_retry_asks_again()
    {
        var page = await ShowAsync();
        await GroupAsync(page, isGrouped: true);
        _searches = _ => RecordingHttpHandler.Json(HttpStatusCode.BadGateway, "{}");

        Click(Section(page, "Kim Ito"), "Show searches");

        page.WaitForAssertion(() => Assert.NotEmpty(Section(page, "Kim Ito").QuerySelectorAll(".searches-failure")));
        Assert.Contains("Kim Ito's searches could not be loaded.", page.Markup, StringComparison.Ordinal);

        _searches = _ => List();
        Click(Section(page, "Kim Ito"), "Retry");

        page.WaitForAssertion(() => Assert.Equal("Kim Ito has no searches that match.", Section(page, "Kim Ito").QuerySelector(".searches-no-match")!.TextContent));
        Assert.Equal("?ownerId=" + Kim, LastQuery());
    }



    private async Task<IRenderedComponent<Searches>> ShowAsync()
    {
        await _terms.CheckAsync(CancellationToken.None);

        return Render<Searches>();
    }



    private HttpResponseMessage Answer(HttpRequestMessage request)
    {
        var path = request.RequestUri!.AbsolutePath;

        if (request.Method == HttpMethod.Post)
        {
            return Json(Search(Kim, "Kim's trip", SearchStatus.Inactive), ContractsJson.Default.SearchResponse);
        }

        if (path.EndsWith("/users/me", StringComparison.Ordinal))
        {
            return Json(Person(Guid.NewGuid(), "Chris Admin", _role), ContractsJson.Default.UserResponse);
        }

        return path.EndsWith("/users", StringComparison.Ordinal)
            ? Json(new Page<UserResponse>([Person(Pat, "Pat Lee", UserRole.Editor), Person(Kim, "Kim Ito", UserRole.Editor)], null, null, 0, 2), ContractsJson.Default.PageUserResponse)
            : _searches(request);
    }



    private static HttpResponseMessage Searches(HttpRequestMessage request)
    {
        var query = request.RequestUri!.Query;
        var later = query.Contains("after", StringComparison.Ordinal) || query.Contains("before", StringComparison.Ordinal);
        var items = new List<SearchResponse>();

        if (!query.Contains(Pat.ToString(), StringComparison.Ordinal))
        {
            items.Add(Search(Kim, "Kim's trip", SearchStatus.Active));
        }

        if (!query.Contains(Kim.ToString(), StringComparison.Ordinal))
        {
            items.Add(Search(Pat, "Pat's trip", SearchStatus.Active));
        }

        return Json(new Page<SearchResponse>(items, "n1", later ? "p1" : null, 0, items.Count), ContractsJson.Default.PageSearchResponse);
    }



    private static HttpResponseMessage List()
    {
        return Json(new Page<SearchResponse>([], null, null, 0, 0), ContractsJson.Default.PageSearchResponse);
    }



    private static HttpResponseMessage Json<T>(T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
    {
        return RecordingHttpHandler.Json(HttpStatusCode.OK, JsonSerializer.Serialize(value, type));
    }



    private static SearchResponse Search(Guid owner, string name, SearchStatus status)
    {
        var definition = new SearchDefinition { Name = name, Brand = Brand.Sandals, NightCount = 7, AdultCount = 2, WindowKind = WindowKind.Recurring };

        return new SearchResponse(Guid.NewGuid(), owner, status, 1, definition);
    }



    private static UserResponse Person(Guid id, string name, UserRole role)
    {
        return new UserResponse
        (
            id,
            name,
            "person@example.com",
            role,
            ActiveSearchCount: 1,
            ActiveSearchLimit: 5,
            TestClock.DefaultStart,
            DisclaimerVersionAccepted: 1,
            DisclaimerAcceptedUtc: TestClock.DefaultStart,
            CanOwnSearch: true,
            TimeZoneId: null,
            DefaultAdultCount: 2,
            DefaultChildCount: 0,
            DefaultInfantCount: 0,
            SessionsValidAfterUtc: null,
            Version: 1
        );
    }



    private string LastQuery()
    {
        return _handler.Requests[^1].Uri.Query;
    }



    private static IRenderedComponent<FluentSelect<string, string>> OwnerSelect(IRenderedComponent<Searches> page)
    {
        return page
            .FindComponents<FluentSelect<string, string>>()
            .Single(select => string.Equals(select.Instance.Label, "Owner", StringComparison.Ordinal));
    }



    private static Task ChooseAsync(IRenderedComponent<Searches> page, string owner)
    {
        return page.InvokeAsync(() => OwnerSelect(page).Instance.ValueChanged.InvokeAsync(owner));
    }



    private static Task GroupAsync(IRenderedComponent<Searches> page, bool isGrouped)
    {
        return page.InvokeAsync(() => page.FindComponent<FluentCheckbox>().Instance.ValueChanged.InvokeAsync(isGrouped));
    }



    private static List<string> Stays(IRenderedComponent<Searches> page)
    {
        return page
            .FindAll(".searches-stay")
            .Select(stay => stay.TextContent.Trim())
            .ToList();
    }



    private static IElement Section(IRenderedComponent<Searches> page, string owner)
    {
        return page
            .FindAll("section.searches-owner")
            .Single(section => string.Equals(section.QuerySelector("h2")!.TextContent, owner, StringComparison.Ordinal));
    }



    private static void Click(IElement section, string text)
    {
        section
            .QuerySelectorAll("fluent-button")
            .Single(button => string.Equals(button.TextContent.Trim(), text, StringComparison.Ordinal))
            .Click();
    }



    private static IElement Button(IRenderedComponent<Searches> page, string text)
    {
        return page
            .FindAll("fluent-button")
            .Single(button => string.Equals(button.TextContent.Trim(), text, StringComparison.Ordinal));
    }
}
