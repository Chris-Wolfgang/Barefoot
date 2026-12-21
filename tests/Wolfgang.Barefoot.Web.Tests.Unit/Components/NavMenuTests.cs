using Bunit;
using Wolfgang.Barefoot.Web.Components.Layout;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="NavMenu"/>: a named navigation landmark with one link per screen that exists.
/// </summary>
public sealed class NavMenuTests : ShellContext
{
    [Fact]
    public void Render_when_shown_links_every_screen_that_exists()
    {
        var menu = Render<NavMenu>();

        var links = menu
            .FindAll("a")
            .Select(link => (Text: link.TextContent.Trim(), Href: link.GetAttribute("href")))
            .ToList();

        Assert.Equal("Main", menu.Find("nav").GetAttribute("aria-label"));
        Assert.Equal([("Home", "/"), ("Searches", "/searches"), ("Results", "/results")], links);
    }
}
