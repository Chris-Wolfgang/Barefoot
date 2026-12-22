using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Web.Components.Editing;
using Wolfgang.Barefoot.Web.Presentation;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components.Editing;

/// <summary>
/// The run order of the search editor (Barefoot#72): five steps, Low to High, labelled.
/// </summary>
public sealed class RunOrderSectionTests : ShellContext
{
    private readonly SearchDraft _draft = SearchDraft.Of(EditorData.Stored);

    private int _changeCount;



    [Fact]
    public void Render_when_shown_offers_the_five_steps_with_the_stored_one_chosen()
    {
        var section = Show();

        var field = section.Field<FluentSelect<RunPriority, RunPriority>>("Run order");
        Assert.Equal(RunPriority.AboveNormal, field.Value);
        Assert.Equal
        (
            ["Low", "Below normal", "Normal", "Above normal", "High"],
            section.FindAll("fluent-option").Select(option => option.TextContent.Trim())
        );
        Assert.Contains("High is for the one you're about to book.", section.Find(".editor-hint").TextContent, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Priority_when_picked_is_the_run_order_of_the_search()
    {
        var section = Show();

        await section.InvokeAsync
        (
            () => section
                .Field<FluentSelect<RunPriority, RunPriority>>("Run order")
                .ValueChanged
                .InvokeAsync(RunPriority.High)
        );

        Assert.Equal(RunPriority.High, _draft.Priority);
        Assert.Equal(99, _draft.ToDefinition().RunOrder);
        Assert.Equal(1, _changeCount);
    }



    private IRenderedComponent<RunOrderSection> Show()
    {
        return Render<RunOrderSection>
        (
            parameters => parameters
                .Add(section => section.Draft, _draft)
                .Add(section => section.OnChanged, EventCallback.Factory.Create(this, () => _changeCount++))
        );
    }
}
