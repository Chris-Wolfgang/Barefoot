using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.Web.Components.Editing;
using Wolfgang.Barefoot.Web.Presentation;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components.Editing;

/// <summary>
/// The departure airports the flight section offers as a person types (Barefoot#67): the browser's own list,
/// so no keystroke reaches the server.
/// </summary>
public sealed class FlightSectionTypeAheadTests : ShellContext
{
    [Fact]
    public void Render_when_flights_are_on_offers_every_departure_airport_by_code_and_city()
    {
        var section = Show(SearchDraft.Of(EditorData.Stored));

        Assert.Equal(FlightSection.AirportListId, section.Field<FluentTextInput>("Departure airports").DataList);
        var list = section.Find("datalist");
        Assert.Equal(FlightSection.AirportListId, list.Id);
        Assert.Equal
        (
            ["JFK|JFK \u00b7 New York", "LGA|LGA \u00b7 New York", "PHL|PHL \u00b7 Philadelphia"],
            list
                .QuerySelectorAll("option")
                .Select(option => option.GetAttribute("value") + "|" + option.GetAttribute("label"))
        );
    }



    [Fact]
    public void Render_when_flights_are_off_offers_no_airport()
    {
        var section = Show(SearchDraft.Of(EditorData.Stored with { IncludeFlights = false, Cabin = null, DepartureAirportIds = [] }));

        Assert.Empty(section.FindAll("datalist"));
    }



    private IRenderedComponent<FlightSection> Show(SearchDraft draft)
    {
        return Render<FlightSection>
        (
            parameters => parameters
                .Add(section => section.Draft, draft)
                .Add(section => section.Airports, EditorData.Airports)
                .Add(section => section.Errors, new Dictionary<string, string>(StringComparer.Ordinal))
                .Add(section => section.OnChanged, EventCallback.Empty)
        );
    }
}
