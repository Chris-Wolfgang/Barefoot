using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Web.Components.Editing;
using Wolfgang.Barefoot.Web.Presentation;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components.Editing;

/// <summary>
/// The flight section of the search editor (Barefoot#65): hidden while flights are off, and the departure
/// airports found by code or city.
/// </summary>
public sealed class FlightSectionTests : ShellContext
{
    private SearchDraft _draft = SearchDraft.Of(EditorData.Stored);

    private Dictionary<string, string> _errors = new(StringComparer.Ordinal);

    private int _changeCount;



    [Fact]
    public async Task Render_when_flights_are_off_shows_only_the_switch()
    {
        _draft = SearchDraft.Of(EditorData.Stored with { IncludeFlights = false, Cabin = null, DepartureAirportIds = [] });
        var section = Show();

        Assert.False(section.Field<FluentSwitch>("Include flights").Value);
        Assert.Single(EditorFields.AllIn(section));

        await section.SwitchFlightsAsync(isOn: true);

        Assert.Equal(Cabin.Economy, section.Field<FluentSelect<Cabin?, Cabin?>>("Cabin").Value);
        Assert.True(section.HasField<FluentTextInput>("Departure airports"));
        Assert.Empty(section.FindAll("ul"));
        Assert.True(_draft.IncludesFlights);
    }



    [Fact]
    public async Task Cabin_when_picked_is_the_cabin_of_the_search()
    {
        var section = Show();

        await section.InvokeAsync(() => section.Field<FluentSelect<Cabin?, Cabin?>>("Cabin").ValueChanged.InvokeAsync(Cabin.PremiumEconomy));

        Assert.Equal(Cabin.PremiumEconomy, _draft.Cabin);
        Assert.Contains("Premium economy", section.Markup, StringComparison.Ordinal);
        Assert.Contains("Business", section.Markup, StringComparison.Ordinal);
        Assert.Contains("First", section.Markup, StringComparison.Ordinal);
        Assert.Equal(1, _changeCount);
    }



    [Fact]
    public async Task Airport_when_the_text_means_one_is_added_and_the_text_cleared()
    {
        var section = Show();
        Assert.Equal(["PHL \u00b7 Philadelphia"], Chosen(section));

        await section.TypeAsync("Departure airports", "jfk");

        Assert.Equal(["JFK \u00b7 New York", "PHL \u00b7 Philadelphia"], Chosen(section));
        Assert.Equal([EditorData.Airports[2].Id, EditorData.Airports[0].Id], _draft.DepartureAirportIds);
        Assert.Null(section.Field<FluentTextInput>("Departure airports").Value);
        Assert.Equal(string.Empty, section.Find(".editor-matches").TextContent.Trim());
        Assert.Equal(1, _changeCount);
    }



    [Fact]
    public async Task Airport_when_the_text_means_several_asks_which_one()
    {
        var section = Show();

        await section.TypeAsync("Departure airports", "New York");

        Assert.Contains("Which one?", section.Find("[role=status]").TextContent, StringComparison.Ordinal);
        Assert.Single(_draft.DepartureAirportIds);

        section.Button("LGA \u00b7 New York").Click();

        Assert.Equal(["LGA \u00b7 New York", "PHL \u00b7 Philadelphia"], Chosen(section));
        Assert.Equal(["Add airport", "Remove LGA", "Remove PHL"], section.Buttons());
    }



    [Fact]
    public async Task Airport_when_none_matches_says_so_and_adding_again_changes_nothing()
    {
        var section = Show();

        await section.TypeAsync("Departure airports", "Paris");
        section.Button("Add airport").Click();

        Assert.Equal("No other departure airport matches \u201cParis\u201d.", section.Find("[role=status]").TextContent.Trim());
        Assert.Single(_draft.DepartureAirportIds);
        Assert.Equal(0, _changeCount);
    }



    [Fact]
    public void Airport_when_removed_is_gone()
    {
        var section = Show();

        section.Button("Remove PHL").Click();

        Assert.Empty(_draft.DepartureAirportIds);
        Assert.Empty(section.FindAll("ul"));
    }



    [Theory]
    [InlineData("Cabin", "Cabin")]
    [InlineData("DepartureAirportIds", "Departure airports")]
    public void Error_when_a_field_is_wrong_is_shown_at_the_field_alone(string field, string label)
    {
        _errors = new Dictionary<string, string>(StringComparer.Ordinal) { [field] = "It is wrong." };

        var section = Show();

        var wrong = Assert.Single(EditorFields.AllIn(section), shown => shown.MessageState is not null);
        Assert.Equal(label, wrong.Label);
        Assert.Equal("It is wrong.", wrong.Message);
        Assert.Equal(MessageState.Error, wrong.MessageState);
    }



    private IRenderedComponent<FlightSection> Show()
    {
        return Render<FlightSection>
        (
            parameters => parameters
                .Add(section => section.Draft, _draft)
                .Add(section => section.Airports, EditorData.Airports)
                .Add(section => section.Errors, _errors)
                .Add(section => section.OnChanged, EventCallback.Factory.Create(this, () => _changeCount++))
        );
    }



    private static List<string> Chosen(IRenderedComponent<FlightSection> section)
    {
        return section
            .FindAll("ul span")
            .Select(airport => airport.TextContent)
            .ToList();
    }
}
