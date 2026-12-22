using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="DatabaseState"/> shows the Admin whether the database is online or paused, asking the API
/// only when the page opens and when the Admin checks again (Barefoot#130; ADR 0001 §5).
/// </summary>
public sealed class DatabaseStatePageTests : ShellContext
{
    private readonly FakeTimeProvider _clock = TestClock.Create();

    private readonly RecordingHttpHandler _handler;

    /// <summary>What the API answers now; a test changes it as it goes.</summary>
    private Func<HttpResponseMessage> _answer = () => Status(DatabaseStatus.Paused);



    public DatabaseStatePageTests()
    {
        _handler = new RecordingHttpHandler(_ => _answer());

        Services.AddSingleton<TimeProvider>(_clock);
        Services.AddScoped(_ => Client());
    }



    [Theory]
    [InlineData(DatabaseStatus.Online, "Online", "database-state-online", "Online at an odd hour means a session is holding it awake.")]
    [InlineData(DatabaseStatus.Paused, "Paused", "database-state-paused", "The database is paused and costs nothing.")]
    [InlineData(DatabaseStatus.NotSet, "Not known", "database-state-unknown", "Azure did not say.")]
    public void Render_when_the_api_answers_shows_the_state_in_words(DatabaseStatus status, string expected, string marker, string said)
    {
        _answer = () => Status(status);

        var page = Render<DatabaseState>();

        var value = page.Find(".database-state-value");
        Assert.Equal(expected, value.TextContent);
        Assert.Contains(marker, value.ClassList);
        Assert.Contains(said, page.Find(".database-state-detail").TextContent, StringComparison.Ordinal);
        Assert.Equal(new Uri("https://api.example.com/api/v0/system/database"), Assert.Single(_handler.Requests).Uri);
    }



    [Fact]
    public void CheckAgain_when_clicked_asks_once_more_and_shows_the_new_state()
    {
        var page = Render<DatabaseState>();
        Assert.Equal("Paused", page.Find(".database-state-value").TextContent);

        _answer = () => Status(DatabaseStatus.Online);
        Button(page, "Check again").Click();

        Assert.Equal("Online", page.Find(".database-state-value").TextContent);
        Assert.Equal(2, _handler.Requests.Count);
    }



    [Fact]
    public void Render_when_the_person_is_not_an_admin_says_who_may_see_it_and_retry_asks_again()
    {
        _answer = () => Problem(HttpStatusCode.Forbidden, "auth.forbidden");

        var page = Render<DatabaseState>();

        Assert.Equal(DatabaseState.AdminsOnly, page.FindComponent<FluentMessageBar>().Instance.Title);
        Assert.Equal("The API's own words.", page.Find(".database-state-failure").TextContent);
        Assert.Empty(page.FindAll(".database-state-value"));

        _answer = () => Status(DatabaseStatus.Online);
        Button(page, "Retry").Click();

        Assert.Equal("Online", page.Find(".database-state-value").TextContent);
        Assert.Empty(page.FindAll(".database-state-failure"));
    }



    [Fact]
    public void Render_when_the_call_fails_says_the_state_could_not_be_read()
    {
        _answer = () => Problem(HttpStatusCode.BadRequest, "request.invalid");

        var page = Render<DatabaseState>();

        Assert.Equal("The database's state could not be read.", page.FindComponent<FluentMessageBar>().Instance.Title);
    }



    [Fact]
    public async Task Render_when_the_database_is_unavailable_shows_the_readiness_screen()
    {
        _answer = () => Problem(HttpStatusCode.ServiceUnavailable, "database.unavailable");

        var page = Render<DatabaseState>();

        // The client sends the call again inside its budget, waiting on this clock between two sends.
        var turn = 0;
        while (page.FindAll(".readiness-unavailable").Count == 0)
        {
            turn++;
            Assert.True(turn <= 1_000, "The page never showed the readiness screen.");

            _clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(TimeSpan.FromMilliseconds(1), CancellationToken.None);
        }

        Assert.Empty(page.FindAll(".database-state-failure"));
    }



    [Fact]
    public void Render_when_the_sign_in_is_over_leaves_it_to_the_layout()
    {
        _answer = () => new HttpResponseMessage(HttpStatusCode.Unauthorized);

        Assert.Equal(HttpStatusCode.Unauthorized, Assert.Throws<ApiCallException>(() => Render<DatabaseState>()).Status);
    }



    [Fact]
    public async Task Prerender_when_the_page_is_asked_for_does_not_query_the_API()
    {
        await using var app = new WebApplicationFactory<Program>();
        await using var host = app.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddScoped(_ => Client())));
        using var browser = host.CreateClient();

        var html = await browser.GetStringAsync(new Uri("/system/database", UriKind.Relative));

        Assert.Contains("Asking Azure whether the database is awake", html, StringComparison.Ordinal);
        Assert.Empty(_handler.Requests);
    }



    [Fact]
    public void Route_when_read_is_the_address_of_the_page()
    {
        var route = Assert.Single(typeof(DatabaseState).GetCustomAttributes(typeof(RouteAttribute), inherit: false).Cast<RouteAttribute>());

        Assert.Equal("/system/database", route.Template);
    }



    [Fact]
    public void StateText_when_the_status_is_not_one_it_knows_says_not_known()
    {
        Assert.Equal(("Not known", DatabaseState.StateDetail(DatabaseStatus.NotSet)), (DatabaseState.StateText((DatabaseStatus)99), DatabaseState.StateDetail((DatabaseStatus)99)));
    }



    private ApiClient.ApiClient Client()
    {
        return ApiClient.ApiClient.Create(_handler.Client(new Uri("https://api.example.com/")), new FixedTokenProvider("token"), _clock);
    }



    private static AngleSharp.Dom.IElement Button(IRenderedComponent<DatabaseState> page, string text)
    {
        return page
            .FindAll("fluent-button")
            .Single(button => string.Equals(button.TextContent.Trim(), text, StringComparison.Ordinal));
    }



    private static HttpResponseMessage Status(DatabaseStatus status)
    {
        return RecordingHttpHandler.Json(HttpStatusCode.OK, JsonSerializer.Serialize(new DatabaseStatusResponse(status), ContractsJson.Default.DatabaseStatusResponse));
    }



    private static HttpResponseMessage Problem(HttpStatusCode status, string code)
    {
        var problem = new ProblemResponse("https://example.com/errors", (int)status, "The API's own words.", code, "error", "trace-1");

        return RecordingHttpHandler.Json(status, JsonSerializer.Serialize(problem, ContractsJson.Default.ProblemResponse));
    }
}
