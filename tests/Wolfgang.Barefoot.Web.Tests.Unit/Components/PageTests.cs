using Bunit;
using Microsoft.AspNetCore.Components;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// The pages of the skeleton: the start page, the place the searches list will fill, and the page for
/// an address that is not one.
/// </summary>
public sealed class PageTests : ShellContext
{
    [Fact]
    public void Home_when_shown_names_the_product_and_links_the_searches()
    {
        var page = Render<Home>();

        Assert.Equal("Barefoot Vacation", page.Find("h1").TextContent);
        Assert.Equal("/searches", page.Find("a").GetAttribute("href"));
    }



    [Fact]
    public void Searches_when_shown_is_headed_as_the_navigation_names_it()
    {
        var page = Render<Searches>();

        Assert.Equal("Searches", page.Find("h1").TextContent);
    }



    [Fact]
    public void NotFound_when_shown_says_so_and_links_the_start_page()
    {
        var page = Render<NotFound>();

        Assert.Equal("Page not found", page.Find("h1").TextContent);
        Assert.Equal("/", page.Find("a").GetAttribute("href"));
    }



    [Theory]
    [InlineData(typeof(Home), "/")]
    [InlineData(typeof(Searches), "/searches")]
    [InlineData(typeof(NotFound), "/not-found")]
    public void Route_when_read_is_the_address_of_the_page(Type page, string expected)
    {
        var route = Assert.Single(page.GetCustomAttributes(typeof(RouteAttribute), inherit: false).Cast<RouteAttribute>());

        Assert.Equal(expected, route.Template);
    }
}
