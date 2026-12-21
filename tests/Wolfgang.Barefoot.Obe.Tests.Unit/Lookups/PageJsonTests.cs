using Wolfgang.Barefoot.Obe.Lookups;
using Wolfgang.Barefoot.Obe.Rooms;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Lookups;

public sealed class PageJsonTests
{
    [Fact]
    public void Read_when_every_member_is_there_reads_by_name_in_any_order()
    {
        var read = PageJson.Read<RoomCardTexts>
        (
            """{"statusText":null,"codeText":"RP","name":"Suite","priceText":"$1","levelText":"Butler Level"}""",
            "the room cards"
        );

        Assert.Equal(new RoomCardTexts("Suite", "Butler Level", "RP", "$1", null), read);
    }



    [Fact]
    public void Read_when_the_script_returned_nothing_throws()
    {
        var thrown = Assert.Throws<BookingSiteException>(() => PageJson.Read<RoomCardTexts>(null, "the room cards"));

        Assert.Equal("The script that reads the room cards returned nothing.", thrown.Message);
    }



    [Fact]
    public void Read_when_the_script_returned_null_throws()
    {
        var thrown = Assert.Throws<BookingSiteException>(() => PageJson.Read<RoomCardTexts>("null", "the room cards"));

        Assert.Equal("The script that reads the room cards returned null.", thrown.Message);
    }



    [Theory]
    [InlineData("not json")]
    [InlineData("""{"name":"Suite","levelText":"Butler Level","priceText":null,"statusText":null}""")]
    [InlineData("""{"name":null,"levelText":"Butler Level","codeText":"RP","priceText":null,"statusText":null}""")]
    [InlineData("""{"name":"Suite","levelText":"Butler Level","codeText":"RP","priceText":null,"statusText":null,"extra":1}""")]
    [InlineData("""{"name":"Suite","levelText":"Butler Level","codeText":7,"priceText":null,"statusText":null}""")]
    public void Read_when_the_answer_is_not_the_shape_expected_throws_with_the_cause(string json)
    {
        var thrown = Assert.Throws<BookingSiteException>(() => PageJson.Read<RoomCardTexts>(json, "the room cards"));

        Assert.StartsWith("The script that reads the room cards returned what does not read: ", thrown.Message, StringComparison.Ordinal);
        Assert.IsAssignableFrom<System.Text.Json.JsonException>(thrown.InnerException);
    }



    [Fact]
    public void Read_when_a_count_is_a_text_throws()
    {
        Assert.Throws<BookingSiteException>(() => PageJson.Read<RoomCardsRead>("""{"cards":[],"unmatched":"0"}""", "the room cards"));
    }
}
