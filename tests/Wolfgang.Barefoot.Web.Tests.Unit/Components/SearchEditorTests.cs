using System.IO.Pipelines;
using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Web.Components.Pages;
using Wolfgang.Barefoot.Web.Tests.Unit.Components.Editing;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// Creating, saving and activating a search in <see cref="SearchEditor"/> (Barefoot#65), read from what is
/// sent to the API and shown afterwards.
/// </summary>
public sealed class SearchEditorTests : EditorContext
{
    [Fact]
    public void Render_when_the_search_is_new_starts_with_the_adults_of_the_profile()
    {
        var page = RenderNew();

        Assert.Equal("New search", page.Find("h1").TextContent);
        Assert.Equal("Draft", page.Find(".editor-state").TextContent);
        Assert.Equal("3", page.Field<FluentTextInput>("Adults").Value);
        Assert.Equal("Needed before it can be activated: resorts, nights, check-in window.", page.Find(".editor-left-out").TextContent);
        Assert.Equal(["Searches", "Back to searches"], page.FindAll("a[href='/searches']").Select(link => link.TextContent));
        Assert.Empty(page.FindAll(".editor-error"));
        Assert.Empty(Changes);
    }



    [Fact]
    public async Task Save_when_only_a_name_is_entered_creates_a_draft_and_goes_on_at_its_own_address()
    {
        var page = RenderNew();
        await page.TypeAsync("Name", " Idea ");
        var readCount = Handler.Requests.Count;

        page.Button("Save as draft").Click();

        var created = Assert.Single(Changes);
        Assert.Equal((HttpMethod.Post, "/api/v0/searches"), (created.Method, created.Uri.AbsolutePath));
        Assert.Equal((" Idea ", 3, 0), (LastSent.Name, LastSent.AdultCount, LastSent.NightCount));
        Assert.EndsWith("/searches/" + SearchId.ToString(), Navigation.Uri, StringComparison.Ordinal);
        Assert.True(Assert.Single(History(), entry => entry.Uri.EndsWith(SearchId.ToString(), StringComparison.Ordinal)).Options.ReplaceHistoryEntry);

        // The router hands the page its new address; it keeps what it shows and reads nothing again.
        page.Render(parameters => parameters.Add(editor => editor.Id, SearchId));

        Assert.Equal("Edit search", page.Find("h1").TextContent);
        Assert.Equal("Idea", page.Field<FluentTextInput>("Name").Value);
        Assert.Contains("Saved.", page.FindAll("[role=status]").Select(status => status.TextContent));
        Assert.Equal(readCount + 1, Handler.Requests.Count);

        await page.TypeAsync("Name", "Plan");
        Assert.DoesNotContain("Saved.", page.FindAll("[role=status]").Select(status => status.TextContent));
        page.Button("Save as draft").Click();

        Assert.Equal((HttpMethod.Put, "\"6\""), (Changes[^1].Method, Changes[^1].IfMatch));
    }



    [Fact]
    public async Task Save_when_clicked_twice_creates_one_search()
    {
        var held = new Pipe();
        var page = RenderNew();
        await page.TypeAsync("Name", "Idea");
        Override = request => request.Method == HttpMethod.Post
            ? new HttpResponseMessage(HttpStatusCode.Created) { Content = new StreamContent(held.Reader.AsStream()) }
            : null;

        page.Button("Save as draft").Click();

        Assert.True(page.Button("Save as draft").HasAttribute("disabled"));
        Assert.True(page.Button("Save and activate").HasAttribute("disabled"));

        // A second click that was already on its way when the first one was handled.
        await page.InvokeAsync(() => page.FindComponents<FluentButton>().Single(button => button.Markup.Contains("Save as draft", StringComparison.Ordinal)).Instance.OnClick.InvokeAsync());

        await held.Writer.WriteAsync(JsonSerializer.SerializeToUtf8Bytes(Search, ContractsJson.Default.SearchResponse), CancellationToken.None);
        await held.Writer.CompleteAsync();
        page.WaitForAssertion(() => Assert.Contains("Saved.", page.Markup, StringComparison.Ordinal));

        Assert.Single(Changes);
        Assert.False(page.Button("Save as draft").HasAttribute("disabled"));
    }



    [Fact]
    public async Task Save_when_the_person_types_on_meanwhile_keeps_what_was_typed()
    {
        var held = new Pipe();
        var page = RenderNew();
        await page.TypeAsync("Name", "Idea");
        var answer = JsonSerializer.SerializeToUtf8Bytes(Search with { Definition = Search.Definition with { Name = "Idea" } }, ContractsJson.Default.SearchResponse);
        Override = _ => new HttpResponseMessage(HttpStatusCode.Created) { Content = new StreamContent(held.Reader.AsStream()) };
        page.Button("Save as draft").Click();

        await page.TypeAsync("Name", "Idea two");
        await held.Writer.WriteAsync(answer, CancellationToken.None);
        await held.Writer.CompleteAsync();

        // The page still takes the new search's address: its own move is not held back by the new changes.
        page.WaitForAssertion(() => Assert.EndsWith("/searches/" + SearchId.ToString(), Navigation.Uri, StringComparison.Ordinal));
        Assert.Equal("Idea two", page.Field<FluentTextInput>("Name").Value);
        Assert.Contains("Save and activate", page.Buttons());
    }



    [Fact]
    public async Task Save_when_a_search_is_changed_keeps_the_values_the_editor_has_no_field_for()
    {
        var page = RenderStored();
        Assert.Equal("Edit search", page.Find("h1").TextContent);

        await page.EnterAsync("Nights", 10);
        page.Button("Save as draft").Click();

        var change = Assert.Single(Changes);
        Assert.Equal((HttpMethod.Put, "/api/v0/searches/" + SearchId.ToString(), "\"5\""), (change.Method, change.Uri.AbsolutePath, change.IfMatch));
        Assert.Equal(TextOf(EditorData.Stored with { NightCount = 10 }), TextOf(LastSent));
        Assert.Contains("Saved.", page.Markup, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Save_when_the_fields_break_a_rule_shows_it_there_and_asks_nothing()
    {
        var page = RenderNew();
        await page.EnterAsync("Nights", 99);

        page.Button("Save as draft").Click();

        Assert.Empty(Changes);
        Assert.Equal("Give the search a name.", page.Field<FluentTextInput>("Name").Message);
        Assert.Equal("A stay is at most 60 nights; 99 was given.", page.Field<FluentTextInput>("Nights").Message);
        Assert.Contains("The search was not saved. Correct the fields that are marked.", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);

        // The marks go as the person corrects the fields.
        await page.EnterAsync("Nights", 7);
        await page.TypeAsync("Name", "Idea");

        Assert.Equal([], EditorFields.AllIn(page).Where(field => field.Message is not null));
        Assert.Equal(string.Empty, page.Find("[role=alert]").TextContent.Trim());
    }



    [Fact]
    public async Task Save_when_the_name_is_taken_shows_it_at_the_name()
    {
        var page = RenderNew();
        await page.TypeAsync("Name", "Spring");
        Override = request => request.Method == HttpMethod.Post
            ? Refusal(HttpStatusCode.Conflict, "search.name_taken", "You already have a search named 'Spring'.")
            : null;

        page.Button("Save as draft").Click();

        Assert.Equal("You already have a search named 'Spring'.", page.Field<FluentTextInput>("Name").Message);
        Assert.Contains("The search was not saved.", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);
        Assert.EndsWith("/searches/new", Navigation.Uri, StringComparison.Ordinal);

        Override = null;
        await page.TypeAsync("Name", "Summer");

        Assert.Null(page.Field<FluentTextInput>("Name").Message);
        Assert.Equal(string.Empty, page.Find("[role=alert]").TextContent.Trim());

        page.Button("Save as draft").Click();

        Assert.Equal("Summer", LastSent.Name);
    }



    [Theory]
    [InlineData(HttpStatusCode.UnprocessableEntity, "search.choice_unknown")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "database.quota_exhausted")]
    public async Task Save_when_the_API_refuses_the_whole_search_says_why_and_keeps_what_was_typed(HttpStatusCode status, string code)
    {
        var page = RenderStored();
        await page.TypeAsync("Name", "Summer");
        Override = _ => Refusal(status, code);

        page.Button("Save as draft").Click();

        Assert.Equal("The API's own words.", page.Find("[role=alert] .editor-problem").TextContent);
        Assert.Equal(" Trace id: trace-1", page.Find("[role=alert] .editor-trace").TextContent);
        Assert.Equal("The search was not saved.", page.FindComponent<FluentMessageBar>().Instance.Title);
        Assert.Equal("Summer", page.Field<FluentTextInput>("Name").Value);

        Override = null;
        page.Button("Save as draft").Click();

        Assert.Empty(page.FindAll(".editor-problem"));
    }



    [Fact]
    public async Task Save_when_the_answer_has_no_problem_says_what_was_answered()
    {
        var page = RenderStored();
        await page.TypeAsync("Name", "Summer");
        Override = _ => new HttpResponseMessage(HttpStatusCode.BadGateway);

        page.Button("Save as draft").Click();

        Assert.Equal("The API answered 502.", page.Find("[role=alert] .editor-problem").TextContent);
        Assert.Empty(page.FindAll(".editor-trace"));
    }



    [Fact]
    public async Task Save_when_the_search_was_changed_elsewhere_offers_a_reload()
    {
        var page = RenderStored();
        await page.TypeAsync("Name", "Summer");
        Override = _ => Refusal(HttpStatusCode.PreconditionFailed, "precondition.failed");

        page.Button("Save as draft").Click();

        Assert.Equal("The search was changed somewhere else since you opened it.", page.FindComponent<FluentMessageBar>().Instance.Title);

        Override = null;
        Search = Search with { Version = 9, Definition = EditorData.Stored with { Name = "Theirs" } };
        page.Button("Reload").Click();

        Assert.Equal("Theirs", page.Field<FluentTextInput>("Name").Value);
        Assert.Empty(page.FindComponents<FluentMessageBar>());

        page.Button("Save as draft").Click();

        Assert.Equal("\"9\"", Changes[^1].IfMatch);
    }



    [Fact]
    public async Task Activate_when_something_is_missing_marks_it_and_asks_nothing()
    {
        var page = RenderNew();
        await page.TypeAsync("Name", "Idea");

        page.Button("Save and activate").Click();

        Assert.Empty(Changes);
        Assert.Equal("A stay is at least 1 night; 0 was given.", page.Field<FluentTextInput>("Nights").Message);
        Assert.Equal("The check-in window is missing a value.", page.Field<FluentSelect<int?, int?>>("From month").Message);
        Assert.Contains("Choose at least one resort.", page.Find("fieldset .editor-error").TextContent, StringComparison.Ordinal);
        Assert.Contains("The search was not activated.", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Activate_when_a_new_search_is_complete_creates_it_and_activates_that_version()
    {
        var page = RenderNew();
        await page.TypeAsync("Name", "Summer");
        await page.EnterAsync("Nights", 7);
        await page.PickAsync("From month", 6);
        await page.PickAsync("From day", 1);
        await page.PickAsync("To month", 6);
        await page.PickAsync("To day", 30);
        await page.TickAsync("Sandals Montego Bay", isTicked: true);
        Assert.Empty(page.FindAll(".editor-left-out"));

        page.Button("Save and activate").Click();

        Assert.Equal
        (
            ["/api/v0/searches", "/api/v0/searches/" + SearchId.ToString() + "/activate"],
            Changes.Select(change => change.Uri.AbsolutePath)
        );
        Assert.Equal("\"6\"", Changes[^1].IfMatch);
        Assert.Equal("Active", page.Find(".editor-state").TextContent);
        Assert.Contains("The search is active: the next run looks it up.", page.Markup, StringComparison.Ordinal);
        Assert.Equal(["Save"], page.Buttons().Where(button => button.Contains("ave", StringComparison.Ordinal)));
    }



    [Fact]
    public void Activate_when_nothing_was_changed_only_activates()
    {
        var page = RenderStored();

        page.Button("Activate").Click();

        var change = Assert.Single(Changes);
        Assert.EndsWith("/activate", change.Uri.AbsolutePath, StringComparison.Ordinal);
        Assert.Equal("\"5\"", change.IfMatch);
        Assert.Equal("Active", page.Find(".editor-state").TextContent);
    }



    [Fact]
    public async Task Activate_when_the_limit_is_reached_keeps_the_saved_changes()
    {
        var page = RenderStored();
        await page.TypeAsync("Name", "Summer");
        Override = request => request.RequestUri!.AbsolutePath.EndsWith("/activate", StringComparison.Ordinal)
            ? Refusal(HttpStatusCode.UnprocessableEntity, "search.active_limit_reached")
            : null;

        page.Button("Save and activate").Click();

        Assert.Equal("The search was not activated.", page.FindComponent<FluentMessageBar>().Instance.Title);
        Assert.Equal("Draft", page.Find(".editor-state").TextContent);

        // The save was done: only the activation is left to ask for.
        Override = null;
        page.Button("Activate").Click();

        Assert.Equal([HttpMethod.Put, HttpMethod.Post, HttpMethod.Post], Changes.Select(change => change.Method));
        Assert.Equal("Active", page.Find(".editor-state").TextContent);
    }



    [Fact]
    public async Task Save_when_the_search_is_active_refuses_to_leave_something_out()
    {
        Search = Search with { Status = SearchStatus.Active };
        var page = RenderStored();
        await page.EnterAsync("Nights", number: null);

        page.Button("Save").Click();

        Assert.Empty(Changes);
        Assert.Equal("A stay is at least 1 night; 0 was given.", page.Field<FluentTextInput>("Nights").Message);
        Assert.Contains("The search was not saved.", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll(".editor-left-out"));
    }



    [Fact]
    public async Task Save_when_the_sign_in_is_over_leaves_it_to_the_layout()
    {
        var page = RenderStored();
        await page.TypeAsync("Name", "Summer");
        Override = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);

        var failure = await Assert.ThrowsAsync<ApiClient.ApiCallException>(() => page.Button("Save as draft").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs()));

        Assert.Equal(HttpStatusCode.Unauthorized, failure.Status);
    }



    private IReadOnlyCollection<Bunit.TestDoubles.NavigationHistory> History()
    {
        return ((Bunit.TestDoubles.BunitNavigationManager)Navigation).History;
    }



    private static string TextOf(SearchDefinition definition)
    {
        return JsonSerializer.Serialize(definition, ContractsJson.Default.SearchDefinition);
    }
}
