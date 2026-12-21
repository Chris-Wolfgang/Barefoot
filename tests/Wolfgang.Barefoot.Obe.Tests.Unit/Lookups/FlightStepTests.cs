using Wolfgang.Barefoot.Obe.Lookups;
using Wolfgang.Barefoot.Obe.Selectors;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Lookups;

/// <summary>
/// Choosing flights on the form, reaching the Flights step and reading it, on a page with no
/// browser behind it.
/// </summary>
public sealed class FlightStepTests
{
    /// <summary>The departure airport suggestion as the site shows it.</summary>
    internal const string Suggestion = "PHILADELPHIA, PENNSYLVANIA(PA), USA (PHL)";

    /// <summary>One nonstop round trip as the itineraries script hands it back.</summary>
    internal const string OneRoundTrip =
        """
        {"headingText":"PHILADELPHIA (PHL) - ST LUCIA HEWANORRA (UVF)","countText":"1 ROUNDTRIP MATCHING YOUR PREFERENCES","cards":[
          {"priceText":"$15,750.66",
           "outbound":{"stopsText":"0 Stops","overnightText":null,"legs":[{"flightNumberText":"American Airlines Flight # 1252\nSunday, Aug 09, 2026\nStandard Economy (Q)","departingText":"Departing:\n06:00 AM Philadelphia Intl Arpt (PHL)","arrivingText":"Arriving:\n01:49 PM Hewanorra Intl (UVF)"}]},
           "return":{"stopsText":"0 Stops","overnightText":null,"legs":[{"flightNumberText":"American Airlines Flight # 823\nFriday, Aug 14, 2026\nStandard Economy (Q)","departingText":"Departing:\n03:29 PM Hewanorra Intl (UVF)","arrivingText":"Arriving:\n08:30 PM Philadelphia Intl Arpt (PHL)"}]}}
        ]}
        """;



    [Fact]
    public async Task ChooseFlightsFromAsync_when_the_site_suggests_the_airport_chooses_it()
    {
        var page = FlightPage();

        await FlightStep.ChooseFlightsFromAsync(page, "PHL", CancellationToken.None);

        Assert.Equal
        (
            [
                $"click {ObeSelectors.YesFlightsChoice}",
                $"type {ObeSelectors.DepartureGatewayInput}=PHL",
                $"click {ObeSelectors.AirportOption("PHL")}",
            ],
            page.Gestures
        );
        Assert.Equal(VacationForm.Settle * 2 + FlightStep.SuggestionSettle, page.Paused);
    }



    [Fact]
    public async Task ChooseFlightsFromAsync_when_there_is_no_flights_choice_throws()
    {
        var page = FlightPage();
        page.Missing.Add(ObeSelectors.YesFlightsChoice);

        var thrown = await Assert.ThrowsAsync<BookingSiteException>(() => FlightStep.ChooseFlightsFromAsync(page, "PHL", CancellationToken.None));

        Assert.Equal("The Vacation form has no choice to include flights.", thrown.Message);
    }



    [Fact]
    public async Task ChooseFlightsFromAsync_when_there_is_no_airport_field_throws()
    {
        var page = FlightPage();
        page.Missing.Add(ObeSelectors.DepartureGatewayInput);

        var thrown = await Assert.ThrowsAsync<BookingSiteException>(() => FlightStep.ChooseFlightsFromAsync(page, "PHL", CancellationToken.None));

        Assert.Equal("The Vacation form has no departure airport field.", thrown.Message);
    }



    [Theory]
    [InlineData("NEWARK, NEW JERSEY(NJ), USA (EWR)")]
    [InlineData(null)]
    public async Task ChooseFlightsFromAsync_when_the_suggestion_is_another_airport_clicks_nothing_and_throws(string? suggestion)
    {
        var page = FlightPage();
        page.Answer(ObeScripts.TextOfVisible(ObeSelectors.AirportOption("PHL")), suggestion);

        var thrown = await Assert.ThrowsAsync<BookingSiteException>(() => FlightStep.ChooseFlightsFromAsync(page, "PHL", CancellationToken.None));

        Assert.Equal("The site does not suggest the departure airport PHL.", thrown.Message);
        Assert.DoesNotContain($"click {ObeSelectors.AirportOption("PHL")}", page.Gestures);
    }



    [Fact]
    public async Task ChooseFlightsFromAsync_when_the_suggestion_cannot_be_clicked_throws()
    {
        var page = FlightPage();
        page.Missing.Add(ObeSelectors.AirportOption("PHL"));

        await Assert.ThrowsAsync<BookingSiteException>(() => FlightStep.ChooseFlightsFromAsync(page, "PHL", CancellationToken.None));
    }



    [Fact]
    public async Task ReachAsync_when_every_step_is_there_goes_through_the_room_details()
    {
        var page = FlightPage();

        await FlightStep.ReachAsync(page, "RP", CancellationToken.None);

        Assert.Equal
        (
            [
                $"click {ObeSelectors.MarkedRoomDetails}",
                $"wait-address {ObeSelectors.RoomDetailsAddress}",
                $"force-click {ObeSelectors.SelectRoomAndContinue}",
                $"wait-address {ObeSelectors.FlightsAddress}",
                "wait-script the round trips",
            ],
            page.Gestures
        );
        Assert.Equal(FlightStep.ListSettle, page.Paused);
    }



    [Theory]
    [InlineData("no-button")]
    [InlineData("no-card")]
    [InlineData(null)]
    public async Task ReachAsync_when_the_room_has_no_details_button_throws(string? marked)
    {
        var page = FlightPage();
        page.Answer(ObeScripts.MarkRoomDetails("RP"), marked);

        var thrown = await Assert.ThrowsAsync<BookingSiteException>(() => FlightStep.ReachAsync(page, "RP", CancellationToken.None));

        Assert.Equal("The room RP has no Room Details button.", thrown.Message);
        Assert.Empty(page.Gestures);
    }



    [Fact]
    public async Task ReachAsync_when_the_marked_button_cannot_be_clicked_throws()
    {
        var page = FlightPage();
        page.Missing.Add(ObeSelectors.MarkedRoomDetails);

        await Assert.ThrowsAsync<BookingSiteException>(() => FlightStep.ReachAsync(page, "RP", CancellationToken.None));
    }



    [Fact]
    public async Task ReachAsync_when_the_details_have_no_continue_button_throws()
    {
        var page = FlightPage();
        page.Missing.Add(ObeSelectors.SelectRoomAndContinue);

        var thrown = await Assert.ThrowsAsync<BookingSiteException>(() => FlightStep.ReachAsync(page, "RP", CancellationToken.None));

        Assert.Equal("The room details have no button to select the room and continue.", thrown.Message);
    }



    [Fact]
    public async Task ReachAsync_when_the_flights_never_open_throws_a_timeout()
    {
        var page = FlightPage();
        page.Missing.Add(ObeSelectors.FlightsAddress);

        var thrown = await Assert.ThrowsAsync<TimeoutException>(() => FlightStep.ReachAsync(page, "RP", CancellationToken.None));

        Assert.Equal("Waited 40 s for the Flights step.", thrown.Message);
    }



    [Fact]
    public async Task ReadAsync_when_there_are_round_trips_opens_their_legs_and_reads_them()
    {
        var page = FlightPage();

        var itineraries = await FlightStep.ReadAsync(page, "PHL", "UVF", "RP", CancellationToken.None);

        var itinerary = Assert.Single(itineraries);
        Assert.Equal(15750.66m, itinerary.TotalAmount);
        Assert.Equal("RP", itinerary.RoomCategoryCode);
        Assert.Equal([$"wait {ObeSelectors.Leg}"], page.Gestures);
        Assert.Equal(FlightStep.ListSettle, page.Paused);
    }



    [Fact]
    public async Task ReadAsync_when_there_is_no_round_trip_reads_an_empty_list_without_waiting_for_legs()
    {
        var page = FlightPage();
        page.Missing.Add(ObeSelectors.ItineraryCards);
        page.Answer(ObeScripts.Itineraries, """{"headingText":"PHILADELPHIA (PHL) - ST LUCIA HEWANORRA (UVF)","countText":"0 ROUNDTRIPS MATCHING YOUR PREFERENCES","cards":[]}""");

        Assert.Empty(await FlightStep.ReadAsync(page, "PHL", "UVF", "RP", CancellationToken.None));
        Assert.Empty(page.Gestures);
    }



    [Fact]
    public async Task ReadAsync_when_the_step_is_for_other_airports_throws_with_the_reader_error()
    {
        var page = FlightPage();

        var thrown = await Assert.ThrowsAsync<BookingSiteException>(() => FlightStep.ReadAsync(page, "EWR", "UVF", "RP", CancellationToken.None));

        Assert.Equal("The Flights step does not read. The Flights step is for PHL to UVF, not EWR to UVF.", thrown.Message);
    }



    [Fact]
    public async Task ReadAsync_when_the_script_answers_nothing_names_the_round_trips()
    {
        var page = FlightPage();
        page.Answer(ObeScripts.Itineraries, [null]);

        var thrown = await Assert.ThrowsAsync<BookingSiteException>(() => FlightStep.ReadAsync(page, "PHL", "UVF", "RP", CancellationToken.None));

        Assert.Equal("The script that reads the round trips returned nothing.", thrown.Message);
    }



    [Fact]
    public async Task ReadAsync_when_the_round_trips_cannot_be_opened_throws()
    {
        var page = FlightPage();
        page.Answer(ObeScripts.OpenItineraries, [null]);

        var thrown = await Assert.ThrowsAsync<BookingSiteException>(() => FlightStep.ReadAsync(page, "PHL", "UVF", "RP", CancellationToken.None));

        Assert.Equal("The round trips could not be opened to show their legs.", thrown.Message);
        Assert.Empty(page.Gestures);
    }



    [Fact]
    public async Task ReachAsync_when_the_room_details_never_open_throws_a_timeout()
    {
        var page = FlightPage();
        page.Missing.Add(ObeSelectors.RoomDetailsAddress);

        var thrown = await Assert.ThrowsAsync<TimeoutException>(() => FlightStep.ReachAsync(page, "RP", CancellationToken.None));

        Assert.Equal("Waited 20 s for the room details.", thrown.Message);
    }



    [Fact]
    public async Task ReadAsync_when_the_legs_never_show_throws_a_timeout()
    {
        var page = FlightPage();
        page.Missing.Add(ObeSelectors.Leg);

        var thrown = await Assert.ThrowsAsync<TimeoutException>(() => FlightStep.ReadAsync(page, "PHL", "UVF", "RP", CancellationToken.None));

        Assert.Equal("Waited 45 s for the legs of the round trips.", thrown.Message);
    }



    /// <summary>
    /// A page on which every flight step is there and every script answers as the site would.
    /// </summary>
    internal static ScriptedBookingPage FlightPage()
    {
        var page = new ScriptedBookingPage();
        page.Answer(ObeScripts.CheckOutState, "shown");
        page.Answer(ObeScripts.RoomCards, RoomStepTests.TwoCards);
        page.Answer(ObeScripts.TextOfVisible(ObeSelectors.AirportOption("PHL")), Suggestion);
        page.Answer(ObeScripts.MarkRoomDetails("RP"), ObeScripts.Marked);
        page.Answer(ObeScripts.OpenItineraries, "1");
        page.Answer(ObeScripts.Itineraries, OneRoundTrip);

        return page;
    }
}
