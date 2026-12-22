using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Web.Components.Layout;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="PageErrorBoundary"/> in the layout (ADR 0008 §13, Barefoot#145): a page that failed does not
/// stand in for the pages the navigation goes to after it.
/// </summary>
public sealed class PageErrorBoundaryTests : ShellContext
{
    private const string Failed = "Something went wrong on this page. The rest of the site still works; reload the page to try again.";



    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();



    [Fact]
    public void Navigate_when_the_page_had_failed_shows_the_next_page()
    {
        var layout = Render<MainLayout>(parameters => parameters.Add(shell => shell.Body, FailingPage.Fragment));
        Assert.Equal(Failed, layout.Find("[role=alert]").TextContent);

        Navigation.NavigateTo("/searches");
        layout.Render(parameters => parameters.Add(shell => shell.Body, "<h1>Another page</h1>"));

        Assert.Equal("Another page", layout.Find("h1").TextContent);
        Assert.Empty(layout.FindAll(".shell-error"));
    }



    [Fact]
    public void Render_when_the_address_is_the_failed_pages_keeps_the_failure()
    {
        var layout = Render<MainLayout>(parameters => parameters.Add(shell => shell.Body, FailingPage.Fragment));

        layout.Render(parameters => parameters.Add(shell => shell.Body, "<h1>Another page</h1>"));

        Assert.Equal(Failed, layout.Find("[role=alert]").TextContent);
        Assert.Empty(layout.FindAll("h1"));
    }



    [Fact]
    public void Navigate_when_the_next_page_fails_too_says_so_in_its_place()
    {
        var layout = Render<MainLayout>(parameters => parameters.Add(shell => shell.Body, FailingPage.Fragment));

        Navigation.NavigateTo("/searches");
        layout.Render(parameters => parameters.Add(shell => shell.Body, FailingPage.Fragment));

        Assert.Equal(Failed, layout.Find("[role=alert]").TextContent);
        Assert.NotEmpty(layout.FindAll("nav"));
    }
}
