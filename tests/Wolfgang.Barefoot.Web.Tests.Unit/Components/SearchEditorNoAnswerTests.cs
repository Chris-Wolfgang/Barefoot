using System.Net;
using Bunit;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Pages;
using Wolfgang.Barefoot.Web.Components.TermsOfUse;
using Wolfgang.Barefoot.Web.Tests.Unit.Components.Editing;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="SearchEditor"/> when no answer of the API comes: the page says so in place and keeps what
/// was typed, rather than going to the layout's error page (Barefoot#921).
/// </summary>
public sealed class SearchEditorNoAnswerTests : EditorContext
{
    [Fact]
    public async Task Save_when_the_connection_drops_keeps_the_edits_and_says_no_answer_came()
    {
        var page = RenderNew();
        await page.TypeAsync("Name", "Idea");
        Override = request => request.Method == HttpMethod.Post
            ? throw new HttpRequestException("dropped")
            : null;

        page.Button("Save as draft").Click();

        Assert.Equal("The search was not saved.", page.FindComponent<FluentMessageBar>().Instance.Title);
        Assert.Equal(CallFailure.NoAnswer, page.Find(".editor-problem").TextContent);
        Assert.Empty(page.FindAll(".editor-trace"));
        Assert.Equal("Idea", page.Field<FluentTextInput>("Name").Value);
        Assert.False(page.Button("Save as draft").HasAttribute("disabled"));

        // Saving again is what the person can do now.
        Override = null;
        page.Button("Save as draft").Click();

        Assert.Equal([HttpMethod.Post, HttpMethod.Post], Changes.Select(change => change.Method));
        Assert.Empty(page.FindAll(".editor-problem"));
    }



    [Fact]
    public void Open_when_what_comes_is_no_answer_of_the_api_says_so_and_retry_opens_it()
    {
        Override = request => request.RequestUri!.AbsolutePath.Contains("/searches/", StringComparison.Ordinal)
            ? RecordingHttpHandler.Json(HttpStatusCode.OK, "<html>not the API</html>")
            : null;

        var page = RenderStored();

        Assert.Equal("The search could not be opened.", page.FindComponent<FluentMessageBar>().Instance.Title);
        Assert.Equal(CallFailure.NoAnswer, page.Find(".editor-problem").TextContent);
        Assert.False(page.HasField<FluentTextInput>("Name"));

        Override = null;
        page.Button("Retry").Click();

        Assert.Equal("Spring", page.Field<FluentTextInput>("Name").Value);
    }
}
