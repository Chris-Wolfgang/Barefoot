using System.Net;
using Bunit;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Pages;
using Wolfgang.Barefoot.Web.Components.TermsOfUse;
using Wolfgang.Barefoot.Web.Tests.Unit.Components.Editing;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="SearchEditor"/> when opening a search gets no answer of the API: the page says so in place
/// and can try again, rather than going to the layout's error page (Barefoot#921). A save that gets no
/// answer is covered by <see cref="SearchEditorFailureTests"/>.
/// </summary>
public sealed class SearchEditorNoAnswerTests : EditorContext
{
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
