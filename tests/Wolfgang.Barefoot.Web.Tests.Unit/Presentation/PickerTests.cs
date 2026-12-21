using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Web.Presentation;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Presentation;

/// <summary>
/// The editor's resort picker, by island, and its search for departure airports.
/// </summary>
public sealed class PickerTests
{
    private static readonly ResortResponse Toc = Resort("SGL", "Sandals Regency La Toc", "St. Lucia", "UVF", 90);

    private static readonly ResortResponse Halcyon = Resort("SHL", "Sandals Halcyon Beach", "St. Lucia", "UVF", 80) with { OfflineSince = new DateOnly(2026, 11, 1) };

    private static readonly ResortResponse Negril = Resort("SNG", "Sandals Negril", "Jamaica", "MBJ", drive: null);

    private static readonly ResortResponse Ochi = Resort("SOR", "Sandals Ochi", "jamaica", "KIN", 100);

    private static readonly ResortResponse Cove = Resort("TCI", "Beaches Turks", "Turks and Caicos", gateway: null, 15) with { Brand = Brand.Beaches };

    private static readonly AirportResponse Newark = Airport("EWR", "Newark Liberty International", "Newark");

    private static readonly AirportResponse Kennedy = Airport("JFK", "John F. Kennedy International", "New York");

    private static readonly AirportResponse Guardia = Airport("LGA", "LaGuardia", "New York");

    private static readonly AirportResponse Hewanorra = Airport("UVF", "Hewanorra International", "Vieux Fort") with { IsDeparture = false };



    [Fact]
    public void Of_when_grouped_sorts_islands_and_resorts_and_names_the_gateways()
    {
        var groups = IslandGroup.Of([Toc, Ochi, Halcyon, Negril, Cove], Brand.Sandals, [Toc.Id]);

        Assert.Equal(["jamaica", "St. Lucia"], groups.Select(group => group.Island));
        Assert.Equal(["KIN, MBJ", "UVF"], groups.Select(group => group.Gateways));
        Assert.Equal(["0 of 2", "1 of 2"], groups.Select(group => group.Chosen));
        Assert.Equal([0, 1], groups.Select(group => group.ChosenCount));
        Assert.Equal
        (
            [
                new ResortPickItem(Halcyon.Id, "Sandals Halcyon Beach", "SHL \u00b7 offline on the site since 1 Nov 2026", IsChosen: false),
                new ResortPickItem(Toc.Id, "Sandals Regency La Toc", "SGL \u00b7 90 min from UVF", IsChosen: true),
            ],
            groups[1].Resorts
        );
        Assert.Equal(["SNG", "SOR \u00b7 100 min from KIN"], groups[0].Resorts.Select(resort => resort.Note));
    }



    [Fact]
    public void Of_when_a_resort_of_another_brand_is_chosen_shows_it()
    {
        var group = Assert.Single(IslandGroup.Of([Cove], Brand.Sandals, [Cove.Id]));

        Assert.Equal("Turks and Caicos", group.Island);
        Assert.Equal(string.Empty, group.Gateways);
        Assert.Equal("TCI", Assert.Single(group.Resorts).Note);
        Assert.Empty(IslandGroup.Of([Cove], Brand.Sandals, []));
    }



    [Theory]
    [InlineData("lga", "LGA")]
    [InlineData(" new york ", "JFK,LGA")]
    [InlineData("international", "EWR,JFK")]
    [InlineData("w", "EWR,JFK,LGA")]
    [InlineData("UVF", "")]
    [InlineData("Paris", "")]
    [InlineData("  ", "")]
    [InlineData(null, "")]
    public void Find_when_text_is_typed_matches_code_name_and_city(string? text, string expected)
    {
        var found = AirportPicker.Find([Guardia, Kennedy, Newark, Hewanorra], text, []);

        Assert.Equal(expected, string.Join(',', found.Select(airport => airport.Code)));
    }



    [Fact]
    public void Find_when_a_code_is_in_another_airports_name_means_the_code()
    {
        var other = Airport("AAA", "Near JFK", "Elsewhere");

        Assert.Equal(["JFK"], AirportPicker.Find([other, Kennedy], "JFK", []).Select(airport => airport.Code));
    }



    [Fact]
    public void Find_when_an_airport_is_chosen_already_leaves_it_out()
    {
        Assert.Equal(["LGA"], AirportPicker.Find([Guardia, Kennedy], "New York", [Kennedy.Id]).Select(airport => airport.Code));
    }



    [Fact]
    public void Find_when_too_many_match_offers_the_first_ones()
    {
        var many = Enumerable
            .Range(10, 12)
            .Select(number => Airport("A" + number, "Many", "Many"))
            .ToList();

        Assert.Equal(AirportPicker.MaxMatchCount, AirportPicker.Find(many, "many", []).Count);
    }



    private static ResortResponse Resort(string code, string name, string island, string? gateway, int? drive)
    {
        return new ResortResponse(Guid.NewGuid(), code, name, ShortName: null, Brand.Sandals, island, gateway, drive, OfflineSince: null, DateTimeOffset.UnixEpoch, SearchCount: null, 1);
    }



    private static AirportResponse Airport(string code, string name, string city)
    {
        return new AirportResponse(Guid.NewGuid(), code, name, city, TimeZoneId: null, IsDeparture: true, IsGateway: false, DateTimeOffset.UnixEpoch, SearchCount: null, 1);
    }
}
