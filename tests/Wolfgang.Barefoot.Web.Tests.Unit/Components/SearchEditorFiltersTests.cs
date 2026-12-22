using System.Net;
using Bunit;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Web.Components.Pages;
using Wolfgang.Barefoot.Web.Tests.Unit.Components.Editing;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// The digest filters in the second pane of <see cref="SearchEditor"/> (Barefoot#68): the room values read
/// with the page, and what is ticked and entered saved with the search.
/// </summary>
public sealed class SearchEditorFiltersTests : EditorContext
{
    private static readonly VocabularyValueResponse Stored = new
    (
        EditorData.Stored.RoomLevelIds[0], VocabularyKind.RoomLevel, "Premium", DateTimeOffset.UnixEpoch, RunsSinceSeenCount: 6, IsStale: true, SearchCount: null
    );

    private static readonly VocabularyValueResponse Oceanview = new
    (
        Guid.NewGuid(), VocabularyKind.RoomView, "Oceanview", DateTimeOffset.UnixEpoch, RunsSinceSeenCount: 0, IsStale: false, SearchCount: null
    );

    private bool _isVocabularyRefused;



    /// <summary>Answers for the room vocabularies, which the context itself does not hold.</summary>
    public SearchEditorFiltersTests()
    {
        Override = request => Vocabulary(request);
    }



    [Fact]
    public void Render_when_a_search_is_opened_shows_its_digest_filters_read_with_the_page()
    {
        var page = RenderStored();

        Assert.Equal(["What to search", "Digest filters"], page.FindAll(".editor-pane h2").Select(heading => heading.FirstChild!.TextContent.Trim()));
        Assert.True(page.Field<FluentCheckbox>("Premium").Value);
        Assert.Equal("not seen in 6 runs", page.Find(".filters-stale .editor-note").TextContent);
        Assert.Equal("90", page.Field<FluentTextInput>("Max drive to resort (minutes)").Value);

        var read = Assert.Single(Handler.Requests, request => request.Uri.AbsolutePath.EndsWith("/vocabulary", StringComparison.Ordinal));
        Assert.DoesNotContain("kind=", read.Uri.Query, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Save_when_a_value_is_ticked_and_a_limit_entered_sends_them_with_the_search()
    {
        var page = RenderStored();

        await page.TickAsync("Oceanview", isTicked: true);
        await page.EnterAsync("Max total price ($)", 7000);
        page.Button("Save as draft").Click();

        Assert.Equal([EditorData.Stored.RoomViewIds[0], Oceanview.Id], LastSent.RoomViewIds);
        Assert.Equal(7000m, LastSent.MaxTotalAmount);
        Assert.Equal(EditorData.Stored.RoomLevelIds, LastSent.RoomLevelIds);
    }



    [Fact]
    public void Render_when_the_room_values_cannot_be_read_says_the_search_could_not_be_opened()
    {
        _isVocabularyRefused = true;

        var page = RenderStored();

        Assert.Equal("The search could not be opened.", page.FindComponent<FluentMessageBar>().Instance.Title);
        Assert.Empty(page.FindAll(".editor-pane"));
    }



    private HttpResponseMessage? Vocabulary(HttpRequestMessage request)
    {
        if (!request.RequestUri!.AbsolutePath.EndsWith("/vocabulary", StringComparison.Ordinal))
        {
            return null;
        }

        return _isVocabularyRefused
            ? Refusal(HttpStatusCode.Forbidden, "auth.forbidden")
            : Json(new Page<VocabularyValueResponse>([Stored, Oceanview], NextCursor: null, PreviousCursor: null, 0, 2), ContractsJson.Default.PageVocabularyValueResponse);
    }
}
