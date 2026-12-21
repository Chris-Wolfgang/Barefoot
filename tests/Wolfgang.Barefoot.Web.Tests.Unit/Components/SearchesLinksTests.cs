using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Pages;
using Wolfgang.Barefoot.Web.Tests.Unit.Components.Editing;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>The links of <see cref="Searches"/> to the search editor (Barefoot#65).</summary>
public sealed class SearchesLinksTests : ShellContext
{
    private const string Id = "3f2a1b0c-9d8e-4f7a-b6c5-d4e3f2a1b0c9";



    [Fact]
    public void Render_when_the_caller_has_no_searches_links_to_a_new_one_twice()
    {
        var page = Show();

        var links = page.FindAll("a[href='/searches/new']");

        Assert.Equal(["New search", "Create your first search"], links.Select(link => link.TextContent));
        Assert.NotNull(page.Find(".searches-toolbar a.searches-new"));
        Assert.NotNull(page.Find(".searches-empty a"));
    }



    [Fact]
    public void Render_when_a_search_is_listed_links_its_name_and_its_first_action_to_the_editor()
    {
        var page = Show(new SearchResponse(Guid.Parse(Id), Guid.NewGuid(), SearchStatus.Draft, 1, EditorData.Stored));

        var name = page.Find("td.searches-name");
        Assert.Equal("Spring", name.TextContent.Trim());
        Assert.Equal("/searches/" + Id, name.QuerySelector("a")!.GetAttribute("href"));

        var edit = page.Find("td.searches-actions > :first-child");
        Assert.Equal("a", edit.LocalName);
        Assert.Equal("/searches/" + Id, edit.GetAttribute("href"));
        Assert.Equal(("Edit", "Edit Spring"), (edit.GetAttribute("title"), edit.GetAttribute("aria-label")));
    }



    private IRenderedComponent<Searches> Show(params SearchResponse[] listed)
    {
        var clock = TestClock.Create();
        var answer = JsonSerializer.Serialize(new Page<SearchResponse>(listed, NextCursor: null, PreviousCursor: null, 0, listed.Length), ContractsJson.Default.PageSearchResponse);
        var handler = new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, answer));
        Services.AddSingleton<TimeProvider>(clock);
        Services.AddScoped(_ => ApiClient.ApiClient.Create(handler.Client(new Uri("https://api.example.com/")), new FixedTokenProvider("token"), clock));

        return Render<Searches>();
    }
}
