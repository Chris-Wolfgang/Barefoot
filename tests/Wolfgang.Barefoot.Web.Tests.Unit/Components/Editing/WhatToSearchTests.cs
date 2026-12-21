using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Web.Components.Editing;
using Wolfgang.Barefoot.Web.Presentation;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components.Editing;

/// <summary>
/// The first pane of the search editor (Barefoot#65): what it shows of a search, and what a person's
/// changes make of it.
/// </summary>
public sealed class WhatToSearchTests : ShellContext
{
    private SearchDraft _draft = SearchDraft.Of(EditorData.Stored);

    private Dictionary<string, string> _errors = new(StringComparer.Ordinal);

    private int _changeCount;



    [Fact]
    public void Render_when_a_search_is_opened_fills_every_field()
    {
        var pane = Show();

        Assert.Equal("Spring", pane.Field<FluentTextInput>("Name").Value);
        Assert.Equal(["Sandals \u00b7 adults only", "Recurring every year"], Pressed(pane));
        Assert.Equal(2, pane.Field<FluentSelect<int?, int?>>("From month").Value);
        Assert.Equal(15, pane.Field<FluentSelect<int?, int?>>("From day").Value);
        Assert.Equal(3, pane.Field<FluentSelect<int?, int?>>("To month").Value);
        Assert.Equal(15, pane.Field<FluentSelect<int?, int?>>("To day").Value);
        Assert.Equal("7", pane.Field<FluentTextInput>("Nights").Value);
        Assert.Equal("2", pane.Field<FluentTextInput>("Adults").Value);
        Assert.Contains("Feb", pane.Markup, StringComparison.Ordinal);
        Assert.Empty(pane.FindAll(".editor-error"));
    }



    [Fact]
    public async Task Change_when_every_field_is_filled_makes_the_definition()
    {
        _draft = SearchDraft.Of(EditorData.Stored with { Brand = Brand.Beaches, ResortIds = [] });
        var pane = Show();

        await pane.TypeAsync("Name", "Summer");
        await pane.PickAsync("From month", 12);
        await pane.PickAsync("From day", 20);
        await pane.PickAsync("To month", 1);
        await pane.PickAsync("To day", 10);
        await pane.EnterAsync("Nights", 5);
        await pane.EnterAsync("Adults", 4);
        await pane.EnterAsync("Children (2\u201315)", 3);
        await pane.EnterAsync("Infants (under 2)", 1);
        await pane.TickAsync("Beaches Negril", isTicked: true);

        var definition = _draft.ToDefinition();
        Assert.Equal("Summer", definition.Name);
        Assert.Equal((12, 20, 1, 10), (definition.RecurringFirstMonth, definition.RecurringFirstDay, definition.RecurringLastMonth, definition.RecurringLastDay));
        Assert.Equal((5, 4, 3, 1), (definition.NightCount, definition.AdultCount, definition.ChildCount, definition.InfantCount));
        Assert.Equal([EditorData.Resorts[2].Id], definition.ResortIds);
        Assert.Equal(10, _changeCount);
    }



    [Fact]
    public void Brand_when_changed_shows_the_children_and_the_resorts_of_the_brand()
    {
        var pane = Show();
        Assert.False(pane.HasField<FluentTextInput>("Children (2\u201315)"));
        Assert.False(pane.HasField<FluentTextInput>("Infants (under 2)"));
        Assert.Equal(["Sandals Montego Bay", "Sandals Regency La Toc"], ResortsIn(pane));

        pane.Button("Beaches \u00b7 families").Click();

        Assert.True(pane.HasField<FluentTextInput>("Children (2\u201315)"));
        Assert.True(pane.HasField<FluentTextInput>("Infants (under 2)"));
        Assert.Equal(["Beaches Negril"], ResortsIn(pane));
        Assert.Equal(["Beaches \u00b7 families", "Recurring every year"], Pressed(pane));
    }



    [Fact]
    public async Task Window_when_changed_to_one_time_shows_dates_instead_of_days_of_the_year()
    {
        var pane = Show();
        Assert.False(pane.HasField<FluentDatePicker<DateOnly?>>("First check-in"));

        pane.Button("One-time dates").Click();

        Assert.False(pane.HasField<FluentSelect<int?, int?>>("From month"));

        await EnterDateAsync(pane, "First check-in", new DateOnly(2027, 2, 15));
        await EnterDateAsync(pane, "Last check-in", new DateOnly(2027, 3, 15));

        var definition = _draft.ToDefinition();
        Assert.Equal(WindowKind.OneTime, definition.WindowKind);
        Assert.Equal(new DateOnly(2027, 2, 15), definition.FirstCheckIn);
        Assert.Equal(new DateOnly(2027, 3, 15), definition.LastCheckIn);
        Assert.Equal(["Sandals \u00b7 adults only", "One-time dates"], Pressed(pane));
    }



    [Fact]
    public void Window_when_no_kind_is_chosen_shows_neither()
    {
        _draft = SearchDraft.Of(EditorData.Stored with { WindowKind = WindowKind.NotSet, Brand = Brand.NotSet });

        var pane = Show();

        Assert.Empty(Pressed(pane));
        Assert.False(pane.HasField<FluentSelect<int?, int?>>("From month"));
        Assert.False(pane.HasField<FluentDatePicker<DateOnly?>>("First check-in"));
        Assert.False(pane.HasField<FluentTextInput>("Children (2\u201315)"));
    }



    [Fact]
    public async Task Month_when_it_becomes_shorter_moves_the_day_and_offers_its_days()
    {
        _draft = SearchDraft.Of(EditorData.Stored with { RecurringFirstMonth = 1, RecurringFirstDay = 31 });
        var pane = Show();
        Assert.Equal(31, pane.Field<FluentSelect<int?, int?>>("From day").Items!.Count());

        await pane.PickAsync("From month", 2);

        Assert.Equal(29, pane.Field<FluentSelect<int?, int?>>("From day").Value);
        Assert.Equal(29, pane.Field<FluentSelect<int?, int?>>("From day").Items!.Count());
    }



    [Fact]
    public async Task Resorts_when_shown_are_grouped_by_island_with_the_gateway_and_the_chosen_island_open()
    {
        var pane = Show();

        Assert.Equal(["Jamaica MBJ 0 of 1", "St. Lucia UVF 1 of 1"], Summaries(pane));
        Assert.Equal([false, true], pane.FindAll("details").Select(island => island.HasAttribute("open")));
        Assert.Equal("SMB \u00b7 90 min from MBJ", pane.Find(".editor-option .editor-note").TextContent);

        await pane.TickAsync("Sandals Regency La Toc", isTicked: false);

        // Clearing the last one does not close the island under the person's hand.
        Assert.Equal(["Jamaica MBJ 0 of 1", "St. Lucia UVF 0 of 1"], Summaries(pane));
        Assert.Equal([false, true], pane.FindAll("details").Select(island => island.HasAttribute("open")));
        Assert.Empty(_draft.ResortIds);
    }



    [Fact]
    public void Resorts_when_the_brand_has_none_says_so()
    {
        var pane = Render<WhatToSearch>(parameters => parameters.Add(page => page.Draft, _draft).Add(page => page.Resorts, []).Add(page => page.Errors, _errors));

        Assert.Contains("No resorts of this brand are known yet.", pane.Markup, StringComparison.Ordinal);
    }



    [Theory]
    [InlineData("Name", "Name")]
    [InlineData("RecurringFirstMonth", "From month")]
    [InlineData("RecurringFirstDay", "From day")]
    [InlineData("RecurringLastMonth", "To month")]
    [InlineData("RecurringLastDay", "To day")]
    [InlineData("NightCount", "Nights")]
    [InlineData("AdultCount", "Adults")]
    [InlineData("ChildCount", "Children (2\u201315)")]
    [InlineData("InfantCount", "Infants (under 2)")]
    [InlineData("FirstCheckIn", "First check-in")]
    [InlineData("LastCheckIn", "Last check-in")]
    public void Error_when_a_field_is_wrong_is_shown_at_the_field_alone(string field, string label)
    {
        _errors = new Dictionary<string, string>(StringComparer.Ordinal) { [field] = "It is wrong." };
        _draft.ChooseBrand(Brand.Beaches);
        _draft.WindowKind = field.EndsWith("CheckIn", StringComparison.Ordinal) ? WindowKind.OneTime : WindowKind.Recurring;

        var pane = Show();

        var wrong = Assert.Single(EditorFields.AllIn(pane), shown => shown.MessageState is not null);
        Assert.Equal(label, wrong.Label);
        Assert.Equal("It is wrong.", wrong.Message);
        Assert.Equal(MessageState.Error, wrong.MessageState);
        Assert.Contains("It is wrong.", pane.Markup, StringComparison.Ordinal);
    }



    [Theory]
    [InlineData("Brand")]
    [InlineData("WindowKind")]
    [InlineData("ResortIds")]
    public void Error_when_a_group_is_wrong_is_shown_in_the_group(string field)
    {
        _errors = new Dictionary<string, string>(StringComparer.Ordinal) { [field] = "It is wrong." };

        var pane = Show();

        Assert.Contains("It is wrong.", Assert.Single(pane.FindAll("fieldset .editor-error")).TextContent, StringComparison.Ordinal);
    }



    private IRenderedComponent<WhatToSearch> Show()
    {
        return Render<WhatToSearch>
        (
            parameters => parameters
                .Add(pane => pane.Draft, _draft)
                .Add(pane => pane.Resorts, EditorData.Resorts)
                .Add(pane => pane.Errors, _errors)
                .Add(pane => pane.OnChanged, EventCallback.Factory.Create(this, () => _changeCount++))
        );
    }



    private static Task EnterDateAsync(IRenderedComponent<WhatToSearch> pane, string label, DateOnly date)
    {
        return pane.InvokeAsync(() => pane.Field<FluentDatePicker<DateOnly?>>(label).ValueChanged.InvokeAsync(date));
    }



    private static List<string> Pressed(IRenderedComponent<WhatToSearch> pane)
    {
        return pane
            .FindAll("[aria-pressed=true]")
            .Select(button => button.TextContent.Trim())
            .ToList();
    }



    private static List<string?> ResortsIn(IRenderedComponent<WhatToSearch> pane)
    {
        return pane
            .FindComponents<FluentCheckbox>()
            .Select(box => box.Instance.Label)
            .ToList();
    }



    private static List<string> Summaries(IRenderedComponent<WhatToSearch> pane)
    {
        return pane
            .FindAll("summary")
            .Select(summary => string.Join(' ', summary.TextContent.Split(' ', StringSplitOptions.RemoveEmptyEntries)))
            .ToList();
    }
}
