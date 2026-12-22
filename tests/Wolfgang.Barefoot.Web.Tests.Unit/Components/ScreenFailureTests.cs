using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Layout;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// Every screen that reads through the API, in the layout, over a client that fails in a way no screen
/// expects (ADR 0008 §13, Barefoot#145): the failure stands in the page's place, the navigation stays, and
/// the next page opens. What the API refuses is each screen's own Failed state, tested with the screen.
/// </summary>
public sealed class ScreenFailureTests : ShellContext
{
    private const string Failed = "Something went wrong on this page. The rest of the site still works; reload the page to try again.";

    /// <summary>The screens that read through the API, at an address of theirs.</summary>
    public static readonly TheoryData<string> Screens = ["/searches", "/searches/new", "/searches/{id}", "/results", "/searches/{id}/results"];

    private readonly RecordingHttpHandler _handler = new(_ => throw new InvalidOperationException("The client failed."));



    /// <summary>Registers a client over a network that fails every call.</summary>
    public ScreenFailureTests()
    {
        Services.AddSingleton<TimeProvider>(TestClock.Create());
        Services.AddScoped
        (
            _ => ApiClient.ApiClient.Create
            (
                _handler.Client(new Uri("https://api.example.com/")),
                new FixedTokenProvider("token"),
                TestClock.Create()
            )
        );
    }



    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();



    [Theory]
    [MemberData(nameof(Screens))]
    public void Open_when_the_client_fails_keeps_the_navigation_and_says_so_in_place(string address)
    {
        var layout = Open(address);

        layout.WaitForAssertion(() => Assert.Equal(Failed, layout.Find("[role=alert]").TextContent));
        Assert.NotEmpty(_handler.Requests);
        Assert.Contains("Home", layout.Find("nav").TextContent, StringComparison.Ordinal);
    }



    [Theory]
    [MemberData(nameof(Screens))]
    public void Navigate_when_the_screen_failed_opens_the_next_page(string address)
    {
        var layout = Open(address);
        layout.WaitForAssertion(() => Assert.Equal(Failed, layout.Find("[role=alert]").TextContent));

        Navigation.NavigateTo("/");
        layout.Render(parameters => parameters.Add(shell => shell.Body, Page(typeof(Home), searchId: null)));

        Assert.Equal("Barefoot Vacation", layout.Find("h1").TextContent);
        Assert.Empty(layout.FindAll(".shell-error"));
    }



    private IRenderedComponent<MainLayout> Open(string address)
    {
        var searchId = Guid.NewGuid();
        Navigation.NavigateTo(address.Replace("{id}", searchId.ToString(), StringComparison.Ordinal));

        var screen = address switch
        {
            "/searches" => typeof(Searches),
            "/searches/new" or "/searches/{id}" => typeof(SearchEditor),
            _ => typeof(Results),
        };
        var id = address.Contains("{id}", StringComparison.Ordinal)
            ? searchId
            : (Guid?)null;

        return Render<MainLayout>(parameters => parameters.Add(shell => shell.Body, Page(screen, id)));
    }



    private static RenderFragment Page(Type screen, Guid? searchId)
    {
        return builder =>
        {
            builder.OpenComponent(0, screen);
            if (searchId is { } id)
            {
                builder.AddComponentParameter(1, screen == typeof(Results) ? nameof(Results.SearchId) : nameof(SearchEditor.Id), id);
            }

            builder.CloseComponent();
        };
    }
}
