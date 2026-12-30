using Bunit;
using Microsoft.AspNetCore.Components;
using Wolfgang.Barefoot.Web.Components.Layout;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="MainLayout"/> after a page has failed: an interactive navigation keeps the layout and gives it
/// the next page as its body, and that page is shown, not the last page's failure (Barefoot#922).
/// </summary>
public sealed class MainLayoutRecoveryTests : ShellContext
{
    [Fact]
    public void Render_when_the_next_page_follows_a_failed_one_shows_the_next_page()
    {
        var layout = Render<MainLayout>(parameters => parameters.Add(shell => shell.Body, FailingPage.Fragment));

        layout.Render(parameters => parameters.Add(shell => shell.Body, Text("The searches page")));

        Assert.Contains("The searches page", layout.Markup, StringComparison.Ordinal);
        Assert.Empty(layout.FindAll("[role=alert]"));
    }



    [Fact]
    public void Render_when_the_next_page_fails_too_says_so_in_its_place()
    {
        var layout = Render<MainLayout>(parameters => parameters.Add(shell => shell.Body, FailingPage.Fragment));

        layout.Render(parameters => parameters.Add(shell => shell.Body, FailingPage.Fragment));

        Assert.Equal
        (
            "Something went wrong on this page. The rest of the site still works; reload the page to try again.",
            layout.Find("[role=alert]").TextContent
        );
    }



    private static RenderFragment Text(string text)
    {
        return builder => builder.AddContent(0, text);
    }
}
