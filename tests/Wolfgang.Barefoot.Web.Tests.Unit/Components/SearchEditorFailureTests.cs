using System.IO.Pipelines;
using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.FluentUI.AspNetCore.Components;
using Microsoft.Identity.Client;
using Microsoft.Identity.Web;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Web.Access;
using Wolfgang.Barefoot.Web.Components.Pages;
using Wolfgang.Barefoot.Web.Tests.Unit.Components.Editing;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// What <see cref="SearchEditor"/> does when a call fails: nothing that was typed is lost, except when the
/// session is over, and then it says so (Barefoot#65).
/// </summary>
public sealed class SearchEditorFailureTests : EditorContext
{
    private const string Unknown = "No answer came, so it is not known whether the search was changed. What you entered is still here.";

    private const string NoAnswer = "The site could not reach its own service. Try again in a moment.";



    /// <summary>Failures that leave open whether a create was made.</summary>
    public static readonly TheoryData<Exception> Lost = new()
    {
        new HttpRequestException("The connection was reset."),
        new TaskCanceledException("It took too long."),
        new JsonException("That was no answer of the API."),
    };



    /// <summary>What a call fails with when the session is over.</summary>
    public static readonly TheoryData<Exception> Endings = new()
    {
        new SessionOverException(),
        new MicrosoftIdentityWebChallengeUserException(new MsalUiRequiredException("user_null", "ada@example.com"), ["scope"]),
        new ApiCallException(HttpStatusCode.Unauthorized, problem: null),
    };



    [Theory]
    [MemberData(nameof(Lost), DisableDiscoveryEnumeration = true)]
    public async Task Create_when_no_answer_comes_keeps_the_form_and_explains_the_name_clash_of_the_retry(Exception failure)
    {
        var page = RenderNew();
        await page.TypeAsync("Name", "Summer");
        await page.EnterAsync("Nights", 7);
        Override = request => request.Method == HttpMethod.Post ? throw failure : null;

        page.Button("Save as draft").Click();

        page.WaitForAssertion(() => Assert.Equal(Unknown, page.FindComponent<FluentMessageBar>().Instance.Title));
        Assert.Equal(NoAnswer, page.Find(".editor-problem").TextContent);
        Assert.Equal("Summer", page.Field<FluentTextInput>("Name").Value);
        Assert.Equal("7", page.Field<FluentTextInput>("Nights").Value);
        Assert.False(page.Button("Save as draft").HasAttribute("disabled"));
        Assert.True(page.FindComponent<NavigationLock>().Instance.ConfirmExternalNavigation);

        Override = request => request.Method == HttpMethod.Post
            ? Refusal(HttpStatusCode.Conflict, "search.name_taken", "You already have a search named 'Summer'.")
            : null;
        page.Button("Save as draft").Click();

        Assert.Equal("You already have a search named 'Summer'.", page.Field<FluentTextInput>("Name").Message);
        Assert.StartsWith("Your last try got no answer and may have saved this search.", page.Find("[role=alert] .editor-maybe-saved").TextContent, StringComparison.Ordinal);
        Assert.Equal("/searches", page.Find(".editor-maybe-saved a").GetAttribute("href"));
    }



    [Fact]
    public async Task Create_when_the_name_is_taken_at_once_does_not_speak_of_a_last_try()
    {
        var page = RenderNew();
        await page.TypeAsync("Name", "Summer");
        Override = request => request.Method == HttpMethod.Post ? Refusal(HttpStatusCode.Conflict, "search.name_taken") : null;

        page.Button("Save as draft").Click();

        Assert.Empty(page.FindAll(".editor-maybe-saved"));
    }



    [Theory]
    [InlineData(HttpStatusCode.NotImplemented, Unknown)]
    [InlineData(HttpStatusCode.InternalServerError, Unknown)]
    [InlineData(HttpStatusCode.Forbidden, "The search was not saved.")]
    public async Task Save_when_something_else_answers_says_whether_it_can_have_been_saved(HttpStatusCode status, string title)
    {
        var page = RenderStored();
        await page.TypeAsync("Name", "Summer");
        Override = _ => new HttpResponseMessage(status);

        page.Button("Save as draft").Click();

        Assert.Equal(title, page.FindComponent<FluentMessageBar>().Instance.Title);
        Assert.Equal("Summer", page.Field<FluentTextInput>("Name").Value);
    }



    [Fact]
    public async Task Save_when_no_token_can_be_fetched_keeps_the_form_and_the_save_is_known_not_to_be_made()
    {
        var page = RenderStored();
        await page.TypeAsync("Name", "Summer");
        Override = _ => throw new MsalServiceException("service_not_available", "Entra is down.");

        page.Button("Save as draft").Click();

        Assert.Equal("The search was not saved.", page.FindComponent<FluentMessageBar>().Instance.Title);
        Assert.Equal(NoAnswer, page.Find(".editor-problem").TextContent);
        Assert.Equal("Summer", page.Field<FluentTextInput>("Name").Value);
    }



    [Fact]
    public async Task Save_when_the_last_one_got_no_answer_says_the_newer_version_may_be_its_own()
    {
        var page = RenderStored();
        await page.TypeAsync("Name", "Summer");
        Override = _ => throw new JsonException("Lost.");
        page.Button("Save as draft").Click();
        Override = _ => Refusal(HttpStatusCode.PreconditionFailed, "precondition.failed");

        page.Button("Save as draft").Click();

        var bar = page.FindComponent<FluentMessageBar>();
        Assert.Equal("The search was changed since you opened it, perhaps by your last try.", bar.Instance.Title);
        Assert.DoesNotContain("not saved", bar.Markup, StringComparison.Ordinal);

        Override = null;
        page.Button("Reload").Click();
        await page.TypeAsync("Name", "Autumn");
        Override = _ => Refusal(HttpStatusCode.PreconditionFailed, "precondition.failed");
        page.Button("Save as draft").Click();

        Assert.Equal("The search was changed somewhere else since you opened it.", page.FindComponent<FluentMessageBar>().Instance.Title);
        Assert.Contains("Your changes were not saved.", page.FindComponent<FluentMessageBar>().Markup, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Save_when_one_has_succeeded_since_the_lost_answer_forgets_it()
    {
        var page = RenderStored();
        await page.TypeAsync("Name", "Summer");
        Override = _ => throw new JsonException("Lost.");
        page.Button("Save as draft").Click();
        Override = null;
        page.Button("Save as draft").Click();
        Assert.Empty(page.FindComponents<FluentMessageBar>());

        await page.TypeAsync("Name", "Autumn");
        Override = _ => Refusal(HttpStatusCode.ServiceUnavailable, "database.quota_exhausted");
        page.Button("Save as draft").Click();

        Assert.Equal("The search was not saved.", page.FindComponent<FluentMessageBar>().Instance.Title);
    }



    [Fact]
    public async Task Activate_when_no_answer_comes_keeps_the_form_and_can_be_tried_again()
    {
        var page = RenderStored();
        await page.TypeAsync("Name", "Summer");
        Override = request => request.RequestUri!.AbsolutePath.EndsWith("/activate", StringComparison.Ordinal) ? throw new JsonException("Lost.") : null;

        page.Button("Save and activate").Click();

        Assert.Equal(Unknown, page.FindComponent<FluentMessageBar>().Instance.Title);
        Assert.Equal("Summer", page.Field<FluentTextInput>("Name").Value);

        Override = null;
        page.Button("Activate").Click();

        Assert.Equal("Active", page.Find(".editor-state").TextContent);
        Assert.Empty(page.FindComponents<FluentMessageBar>());

        await page.TypeAsync("Name", "Autumn");
        Override = _ => Refusal(HttpStatusCode.ServiceUnavailable, "database.quota_exhausted");
        page.Button("Save").Click();

        Assert.Equal("The search was not saved.", page.FindComponent<FluentMessageBar>().Instance.Title);
    }



    [Fact]
    public async Task Reload_when_it_fails_keeps_the_form_and_can_be_tried_again()
    {
        var page = RenderStored();
        await page.TypeAsync("Name", "Summer");
        Override = _ => Refusal(HttpStatusCode.PreconditionFailed, "precondition.failed");
        page.Button("Save as draft").Click();

        Override = _ => Refusal(HttpStatusCode.ServiceUnavailable, "database.quota_exhausted");
        page.Button("Reload").Click();

        Assert.Equal
        (
            ["The search was changed somewhere else since you opened it.", "The search was not reloaded."],
            page.FindComponents<FluentMessageBar>().Select(bar => bar.Instance.Title)
        );
        Assert.Equal("The API's own words.", page.Find(".editor-problem").TextContent);
        Assert.Equal("Summer", page.Field<FluentTextInput>("Name").Value);

        Override = null;
        page.Button("Reload").Click();

        Assert.Equal("Spring", page.Field<FluentTextInput>("Name").Value);
        Assert.Empty(page.FindComponents<FluentMessageBar>());
    }



    [Fact]
    public async Task Activate_when_the_page_went_on_to_a_new_search_leaves_that_one_alone()
    {
        var held = new Pipe();
        var page = RenderStored();
        Override = request => request.Method == HttpMethod.Post
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(held.Reader.AsStream()) }
            : null;
        page.Button("Activate").Click();
        page.Render(parameters => parameters.Add(editor => editor.Id, null));
        page.WaitForAssertion(() => Assert.Equal("New search", page.Find("h1").TextContent));

        await held.Writer.WriteAsync(JsonSerializer.SerializeToUtf8Bytes(Search with { Status = SearchStatus.Active }, ContractsJson.Default.SearchResponse), CancellationToken.None);
        await held.Writer.CompleteAsync();

        page.WaitForAssertion(() => Assert.False(page.Button("Save as draft").HasAttribute("disabled")));
        Assert.Equal("Draft", page.Find(".editor-state").TextContent);
    }



    [Theory]
    [MemberData(nameof(Endings), DisableDiscoveryEnumeration = true)]
    public async Task Save_when_the_session_is_over_takes_the_form_away_and_says_the_changes_are_lost(Exception failure)
    {
        var page = RenderStored();
        await page.TypeAsync("Name", "Summer");
        Override = _ => throw failure;

        page.Button("Save as draft").Click();

        Assert.Equal("Your session has ended.", page.FindComponent<FluentMessageBar>().Instance.Title);
        Assert.Equal("Your changes were not saved and have to be entered again. Sign in again to go on.", page.Find("[role=alert] .editor-ended").TextContent);
        Assert.Empty(EditorFields.AllIn(page));
        Assert.Equal(["Sign in again"], page.Buttons());
        Assert.DoesNotContain("Summer", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("ada@example.com", page.Markup, StringComparison.Ordinal);
        Assert.False(page.FindComponent<NavigationLock>().Instance.ConfirmExternalNavigation);

        // The layout ends the session and leads to the sign-in from here (SignInAgainTests).
        var passed = await Assert.ThrowsAnyAsync<Exception>(() => page.Button("Sign in again").ClickAsync(new MouseEventArgs()));
        Assert.Same(failure, passed);
    }



    [Fact]
    public void Activate_when_the_session_is_over_and_nothing_was_typed_says_only_that()
    {
        var page = RenderStored();
        Override = _ => throw new SessionOverException();

        page.Button("Activate").Click();

        Assert.Equal("The search was not activated. Sign in again to go on.", page.Find(".editor-ended").TextContent);
    }
}
