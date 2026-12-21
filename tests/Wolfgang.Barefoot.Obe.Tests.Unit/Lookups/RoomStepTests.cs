using Wolfgang.Barefoot.Obe.Lookups;
using Wolfgang.Barefoot.Obe.Selectors;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Lookups;

public sealed class RoomStepTests
{
    /// <summary>Two cards as the room cards script hands them back: one priced, one sold out.</summary>
    internal const string TwoCards =
        """
        {"cards":[
          {"name":"Grande Suite","levelText":"Butler Level","codeText":"RP","priceText":"Room All\u2013Inclusive Price: $14,044","statusText":null},
          {"name":"Club Room","levelText":"Club Level","codeText":"CL","priceText":null,"statusText":"SOLD OUT for your dates"}
        ],"unmatched":0}
        """;



    [Fact]
    public async Task ReadAsync_when_the_cards_read_returns_every_room_in_page_order()
    {
        var page = new ScriptedBookingPage();
        page.Answer(ObeScripts.RoomCards, TwoCards);

        var rooms = await RoomStep.ReadAsync(page, CancellationToken.None);

        Assert.Equal(["RP", "CL"], rooms.Select(room => room.CategoryCode));
        Assert.Equal(14044m, rooms[0].TotalAmount);
        Assert.True(rooms[1].IsSoldOut);
        Assert.Equal([$"wait {ObeSelectors.RoomListReady}"], page.Gestures);
        Assert.Equal(RoomStep.ListSettle, page.Paused);
    }



    [Fact]
    public async Task ReadAsync_when_a_code_is_on_no_card_of_its_own_throws()
    {
        var page = new ScriptedBookingPage();
        page.Answer(ObeScripts.RoomCards, """{"cards":[],"unmatched":2}""");

        var thrown = await Assert.ThrowsAsync<BookingSiteException>(() => RoomStep.ReadAsync(page, CancellationToken.None));

        Assert.Equal("2 category codes on the Room step are not on a card of their own.", thrown.Message);
    }



    [Fact]
    public async Task ReadAsync_when_the_list_does_not_read_throws_with_the_reader_error()
    {
        var page = new ScriptedBookingPage();
        page.Answer(ObeScripts.RoomCards, """{"cards":[],"unmatched":0}""");

        var thrown = await Assert.ThrowsAsync<BookingSiteException>(() => RoomStep.ReadAsync(page, CancellationToken.None));

        Assert.Equal("The room list does not read. The room list has no cards.", thrown.Message);
    }



    [Fact]
    public async Task ReadAsync_when_the_list_never_loads_throws_a_timeout()
    {
        var page = new ScriptedBookingPage();
        page.Missing.Add(ObeSelectors.RoomListReady);

        var thrown = await Assert.ThrowsAsync<TimeoutException>(() => RoomStep.ReadAsync(page, CancellationToken.None));

        Assert.Equal("Waited 45 s for the room list.", thrown.Message);
    }



    [Fact]
    public async Task ReadAsync_when_the_script_answers_nothing_names_the_room_cards()
    {
        var thrown = await Assert.ThrowsAsync<BookingSiteException>(() => RoomStep.ReadAsync(new ScriptedBookingPage(), CancellationToken.None));

        Assert.Equal("The script that reads the room cards returned nothing.", thrown.Message);
    }
}
