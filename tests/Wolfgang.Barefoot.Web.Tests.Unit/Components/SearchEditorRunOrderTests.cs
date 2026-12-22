using Bunit;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Web.Components.Pages;
using Wolfgang.Barefoot.Web.Tests.Unit.Components.Editing;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// The run order is edited in its own section of <see cref="SearchEditor"/> and saved with the search
/// (DESIGN §12; Barefoot#72).
/// </summary>
public sealed class SearchEditorRunOrderTests : EditorContext
{
    [Fact]
    public async Task Save_when_the_run_order_was_changed_sends_its_stored_value()
    {
        var page = RenderStored();
        Assert.Equal("Run order", page.Find("#editor-run-order").FirstChild?.TextContent.Trim());

        await page.InvokeAsync
        (
            () => page
                .Field<FluentSelect<RunPriority, RunPriority>>("Run order")
                .ValueChanged
                .InvokeAsync(RunPriority.Low)
        );
        page.Button("Save as draft").Click();

        Assert.Equal(1, LastSent.RunOrder);
    }



    [Fact]
    public void Render_when_the_search_is_new_starts_at_normal()
    {
        var page = RenderNew();

        Assert.Equal(RunPriority.Normal, page.Field<FluentSelect<RunPriority, RunPriority>>("Run order").Value);
    }
}
