using System.IO.Pipelines;
using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Pages;
using Wolfgang.Barefoot.Web.Tests.Unit.Components.Editing;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// The states of <see cref="SearchEditor"/> while it opens (ADR 0008 §13), its two addresses, and what it
/// does when a person leaves with changes that are not saved (Barefoot#65).
/// </summary>
public sealed class SearchEditorStateTests : EditorContext
{
    [Fact]
    public void Route_when_read_is_the_new_search_and_the_one_with_an_id()
    {
        var routes = typeof(SearchEditor).GetCustomAttributes(typeof(RouteAttribute), inherit: false).Cast<RouteAttribute>();

        Assert.Equal(["/searches/new", "/searches/{Id:guid}"], routes.Select(route => route.Template).Order(StringComparer.Ordinal));
    }



    [Fact]
    public void Render_when_the_search_cannot_be_read_says_why_and_retry_opens_it()
    {
        Override = request => request.RequestUri!.AbsolutePath.Contains("/searches/", StringComparison.Ordinal)
            ? Refusal(HttpStatusCode.NotFound, "search.not_found")
            : null;

        var page = RenderStored();

        Assert.Equal("The search could not be opened.", page.FindComponent<FluentMessageBar>().Instance.Title);
        Assert.Equal("The API's own words.", page.Find(".editor-problem").TextContent);
        Assert.False(page.HasField<FluentTextInput>("Name"));

        Override = null;
        page.Button("Retry").Click();

        Assert.Equal("Spring", page.Field<FluentTextInput>("Name").Value);
        Assert.Empty(page.FindAll(".editor-problem"));
    }



    [Fact]
    public void Render_when_the_database_is_not_ready_shows_that_in_place_of_the_page()
    {
        Override = _ => Refusal(HttpStatusCode.ServiceUnavailable, "database.quota_exhausted");

        var page = RenderNew();

        Assert.NotEmpty(page.FindAll(".readiness-allowance-used-up"));
        Assert.Empty(page.FindAll(".editor-problem"));

        Override = null;
        page.Button("Retry").Click();

        Assert.True(page.HasField<FluentTextInput>("Name"));
    }



    [Fact]
    public void Render_when_the_sign_in_is_over_leaves_it_to_the_layout()
    {
        Override = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);

        Assert.Equal(HttpStatusCode.Unauthorized, Assert.Throws<ApiCallException>(RenderNew).Status);
    }



    [Fact]
    public async Task Render_when_another_search_is_asked_for_reads_it_and_drops_the_answer_of_the_first()
    {
        var held = new Pipe();
        Override = request => request.RequestUri!.AbsolutePath.Contains("/searches/", StringComparison.Ordinal)
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(held.Reader.AsStream()) }
            : null;
        var page = RenderStored();
        Assert.Equal("Opening the search\u2026", page.Find("[role=status]").TextContent);

        Override = null;
        page.Render(parameters => parameters.Add(editor => editor.Id, null));

        Assert.Equal("New search", page.Find("h1").TextContent);
        page.WaitForAssertion(() => Assert.True(page.HasField<FluentTextInput>("Name")));

        await held.Writer.CompleteAsync(new IOException("Too late."));
        await page.InvokeAsync(() => { });

        Assert.Equal(string.Empty, page.Field<FluentTextInput>("Name").Value);
        Assert.Equal("Draft", page.Find(".editor-state").TextContent);

        page.Render(parameters => parameters.Add(editor => editor.Id, SearchId));

        page.WaitForAssertion(() => Assert.Equal("Spring", page.Field<FluentTextInput>("Name").Value));
    }



    [Fact]
    public async Task Prerender_when_the_page_is_asked_for_does_not_query_the_API()
    {
        await using var app = new WebApplicationFactory<Program>();
        await using var host = app.WithWebHostBuilder
        (
            builder => builder.ConfigureTestServices
            (
                services => services.AddScoped(_ => ApiClient.ApiClient.Create(Handler.Client(new Uri("https://api.example.com/")), new FixedTokenProvider("token"), Clock))
            )
        );
        using var browser = host.CreateClient();

        var html = await browser.GetStringAsync(new Uri("/searches/new", UriKind.Relative));

        Assert.Contains("Opening the search", html, StringComparison.Ordinal);
        Assert.Empty(Handler.Requests);
    }



    [Fact]
    public async Task Leave_when_there_are_changes_asks_first_and_goes_once_told_to()
    {
        var page = RenderStored();
        await page.TypeAsync("Name", "Summer");
        Assert.True(page.FindComponent<NavigationLock>().Instance.ConfirmExternalNavigation);

        await page.InvokeAsync(() => Navigation.NavigateTo("/searches"));

        Assert.EndsWith(SearchId.ToString(), Navigation.Uri, StringComparison.Ordinal);
        Assert.Equal("You have changes that are not saved.", page.FindComponent<FluentMessageBar>().Instance.Title);

        // Closed without an answer, the question would not come back and every link would seem dead.
        Assert.False(page.FindComponent<FluentMessageBar>().Instance.AllowDismiss);

        page.Button("Stay here").Click();

        Assert.Empty(page.FindComponents<FluentMessageBar>());
        Assert.Equal("Summer", page.Field<FluentTextInput>("Name").Value);

        await page.InvokeAsync(() => Navigation.NavigateTo("/searches"));
        page.Button("Leave without saving").Click();

        Assert.EndsWith("/searches", Navigation.Uri, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Leave_when_a_save_is_under_way_waits_for_it()
    {
        var held = new Pipe();
        var page = RenderNew();
        await page.TypeAsync("Name", "Idea");
        Override = _ => new HttpResponseMessage(HttpStatusCode.Created) { Content = new StreamContent(held.Reader.AsStream()) };
        page.Button("Save as draft").Click();

        await page.InvokeAsync(() => Navigation.NavigateTo("/searches"));

        Assert.True(page.Button("Leave without saving").HasAttribute("disabled"));

        await held.Writer.WriteAsync(JsonSerializer.SerializeToUtf8Bytes(Search, ContractsJson.Default.SearchResponse), CancellationToken.None);
        await held.Writer.CompleteAsync();
        page.WaitForAssertion(() => Assert.EndsWith(SearchId.ToString(), Navigation.Uri, StringComparison.Ordinal));

        page.WaitForAssertion(() => Assert.DoesNotContain("Leave without saving", page.Buttons()));
    }



    [Fact]
    public async Task Leave_when_nothing_is_unsaved_goes_at_once()
    {
        var page = RenderStored();
        Assert.False(page.FindComponent<NavigationLock>().Instance.ConfirmExternalNavigation);

        await page.InvokeAsync(() => Navigation.NavigateTo("/searches"));

        Assert.EndsWith("/searches", Navigation.Uri, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Leave_when_the_new_search_was_saved_and_changed_again_asks()
    {
        var page = RenderNew();
        await page.TypeAsync("Name", "Idea");
        page.Button("Save as draft").Click();
        page.Render(parameters => parameters.Add(editor => editor.Id, SearchId));
        await page.TypeAsync("Name", "Plan");

        await page.InvokeAsync(() => Navigation.NavigateTo("/searches"));

        Assert.EndsWith(SearchId.ToString(), Navigation.Uri, StringComparison.Ordinal);
        Assert.Contains("Leave without saving", page.Buttons());
    }
}
