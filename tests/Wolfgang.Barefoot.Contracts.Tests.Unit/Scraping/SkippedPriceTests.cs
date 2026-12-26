using System.Text.Json;
using Wolfgang.Barefoot.Contracts.Scraping;

namespace Wolfgang.Barefoot.Contracts.Tests.Unit.Scraping;

/// <summary>
/// A result names the cards the scraper skipped for a price above $99,999.99, and leaves the member
/// out of the body when it skipped none (Barefoot#916).
/// </summary>
public sealed class SkippedPriceTests
{
    private static readonly Guid Attempt = Guid.Parse("aeb5c6d7-e8f9-4a01-9b23-c4d5e6f70819");



    [Fact]
    public void SkippedPrice_when_made_carries_the_card_the_room_and_the_price_text()
    {
        var skipped = new SkippedPrice(3, "OWB", "$128,418.50");

        Assert.Equal(3, skipped.CardNumber);
        Assert.Equal("OWB", skipped.RoomCategoryCode);
        Assert.Equal("$128,418.50", skipped.PriceText);
    }



    [Fact]
    public void Serialize_when_a_rooms_result_skipped_nothing_leaves_skippedPrices_out()
    {
        var json = JsonSerializer.Serialize(new RoomsResult(Attempt, [], Error: null), ContractsJson.Default.RoomsResult);

        Assert.DoesNotContain("skippedPrices", json, StringComparison.Ordinal);
    }



    [Fact]
    public void Serialize_when_a_flights_result_skipped_a_card_writes_it_and_reads_it_back()
    {
        var result = new FlightsResult(Attempt, [], Error: null, SkippedPrices: [new SkippedPrice(1, "RP", "$100,000")]);

        var json = JsonSerializer.Serialize(result, ContractsJson.Default.FlightsResult);
        var read = JsonSerializer.Deserialize(json, ContractsJson.Default.FlightsResult);

        Assert.Contains("""
            "skippedPrices":[{"cardNumber":1,"roomCategoryCode":"RP","priceText":"$100,000"}]
            """, json, StringComparison.Ordinal);
        Assert.Equal([new SkippedPrice(1, "RP", "$100,000")], read!.SkippedPrices);
    }
}
