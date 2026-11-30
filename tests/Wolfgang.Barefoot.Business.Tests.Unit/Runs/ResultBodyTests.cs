using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// A reported result says exactly one thing, and its hash tells one body from another
/// (ADR 0003; ADR 0017 §9).
/// </summary>
public sealed class ResultBodyTests
{
    private static readonly Guid Attempt = Guid.Parse("aeb5c6d7-e8f9-4a01-9b23-c4d5e6f70819");

    private static readonly Guid OtherAttempt = Guid.Parse("bfc6d7e8-f9a0-4b12-8c34-d5e6f708192a");



    [Fact]
    public void StatusOf_when_rooms_were_found_is_Succeeded_even_when_the_list_is_empty()
    {
        Assert.Equal(WorkStatus.Succeeded, ResultBody.StatusOf(new RoomsResult(Attempt, [Room()], Error: null)));
        Assert.Equal(WorkStatus.Succeeded, ResultBody.StatusOf(new RoomsResult(Attempt, [], Error: null)));
    }



    [Fact]
    public void StatusOf_when_the_lookup_failed_is_Failed()
    {
        Assert.Equal(WorkStatus.Failed, ResultBody.StatusOf(new RoomsResult(Attempt, Rooms: null, "The page timed out.")));
        Assert.Equal(WorkStatus.Failed, ResultBody.StatusOf(new FlightsResult(Attempt, Options: null, "The page timed out.")));
    }



    [Fact]
    public void StatusOf_when_the_site_does_not_offer_what_was_asked_is_NotAvailable()
    {
        Assert.Equal
        (
            WorkStatus.NotAvailable,
            ResultBody.StatusOf(new RoomsResult(Attempt, Rooms: null, Error: null, "The resort is closed."))
        );
        Assert.Equal
        (
            WorkStatus.NotAvailable,
            ResultBody.StatusOf(new FlightsResult(Attempt, Options: null, Error: null, "Flights are not on sale yet."))
        );
    }



    [Fact]
    public void StatusOf_when_round_trips_were_found_is_Succeeded_even_when_the_list_is_empty()
    {
        Assert.Equal(WorkStatus.Succeeded, ResultBody.StatusOf(new FlightsResult(Attempt, [Itinerary()], Error: null)));
        Assert.Equal(WorkStatus.Succeeded, ResultBody.StatusOf(new FlightsResult(Attempt, [], Error: null)));
    }



    [Theory]
    [InlineData(true, "It failed.", null)]
    [InlineData(true, null, "Not offered.")]
    [InlineData(true, "It failed.", "Not offered.")]
    [InlineData(false, "It failed.", "Not offered.")]
    [InlineData(false, null, null)]
    [InlineData(false, "", null)]
    [InlineData(false, "  ", null)]
    [InlineData(false, null, "")]
    [InlineData(false, null, "  ")]
    public void StatusOf_when_the_result_does_not_say_exactly_one_thing_is_null(bool hasFindings, string? error, string? notAvailable)
    {
        var rooms = new RoomsResult(Attempt, hasFindings ? [] : null, error, notAvailable);
        var flights = new FlightsResult(Attempt, hasFindings ? [] : null, error, notAvailable);

        Assert.Null(ResultBody.StatusOf(rooms));
        Assert.Null(ResultBody.StatusOf(flights));
    }



    [Fact]
    public void Sha256Of_when_given_a_result_is_64_lower_case_hexadecimal_digits()
    {
        var hash = ResultBody.Sha256Of(new RoomsResult(Attempt, [Room()], Error: null));

        Assert.Equal(64, hash.Length);
        Assert.Matches("^[0-9a-f]{64}$", hash);
    }



    [Fact]
    public void Sha256Of_when_given_a_known_result_is_the_hash_of_its_json()
    {
        var hash = ResultBody.Sha256Of(new RoomsResult(Attempt, Rooms: null, "The page timed out."));

        // SHA-256 of {"Attempt":"aeb5c6d7-e8f9-4a01-9b23-c4d5e6f70819","Rooms":null,"Error":"The page timed out.","NotAvailable":null}
        Assert.Equal(KnownHash, hash);
    }



    [Fact]
    public void Sha256Of_when_two_results_have_the_same_content_is_the_same()
    {
        var first = new RoomsResult(Attempt, [Room(), Room() with { CategoryCode = "OV" }], Error: null);
        var second = new RoomsResult(Attempt, [Room(), Room() with { CategoryCode = "OV" }], Error: null);

        Assert.Equal(ResultBody.Sha256Of(first), ResultBody.Sha256Of(second));
        Assert.Equal
        (
            ResultBody.Sha256Of(new FlightsResult(Attempt, [Itinerary()], Error: null)),
            ResultBody.Sha256Of(new FlightsResult(Attempt, [Itinerary()], Error: null))
        );
    }



    [Fact]
    public void Sha256Of_when_anything_in_the_result_differs_is_different()
    {
        var result = new RoomsResult(Attempt, [Room(), Room() with { CategoryCode = "OV" }], Error: null);
        string[] hashes =
        [
            ResultBody.Sha256Of(result),
            ResultBody.Sha256Of(result with { Attempt = OtherAttempt }),
            ResultBody.Sha256Of(result with { Rooms = [Room() with { CategoryCode = "OV" }, Room()] }),
            ResultBody.Sha256Of(result with { Rooms = [Room()] }),
            ResultBody.Sha256Of(result with { Rooms = [Room() with { TotalAmount = 4100.01m }, Room() with { CategoryCode = "OV" }] }),
            ResultBody.Sha256Of(result with { Rooms = [Room() with { Features = ["Butler"] }, Room() with { CategoryCode = "OV" }] }),
            ResultBody.Sha256Of(result with { Rooms = [] }),
            ResultBody.Sha256Of(new RoomsResult(Attempt, Rooms: null, "The page timed out.")),
            ResultBody.Sha256Of(new RoomsResult(Attempt, Rooms: null, Error: null, "The page timed out.")),
        ];

        Assert.Equal(hashes.Length, hashes.Distinct(StringComparer.Ordinal).Count());
    }



    [Fact]
    public void Sha256Of_when_a_flights_result_differs_is_different()
    {
        var result = new FlightsResult(Attempt, [Itinerary()], Error: null);
        string[] hashes =
        [
            ResultBody.Sha256Of(result),
            ResultBody.Sha256Of(result with { Attempt = OtherAttempt }),
            ResultBody.Sha256Of(result with { Options = [Itinerary() with { TotalAmount = 912.41m }] }),
            ResultBody.Sha256Of(result with { Options = [] }),
            ResultBody.Sha256Of(new FlightsResult(Attempt, Options: null, "The page timed out.")),
        ];

        Assert.Equal(hashes.Length, hashes.Distinct(StringComparer.Ordinal).Count());
    }



    [Fact]
    public void Calls_when_the_result_is_null_throw()
    {
        Assert.Throws<ArgumentNullException>("result", () => ResultBody.StatusOf((RoomsResult)null!));
        Assert.Throws<ArgumentNullException>("result", () => ResultBody.StatusOf((FlightsResult)null!));
        Assert.Throws<ArgumentNullException>("result", () => ResultBody.Sha256Of((RoomsResult)null!));
        Assert.Throws<ArgumentNullException>("result", () => ResultBody.Sha256Of((FlightsResult)null!));
    }



    private const string KnownHash = "3519671d1401d951012490cfc26935f513d1b6982221791534519a5f58de9c5c";



    private static ScrapedRoom Room()
    {
        return new ScrapedRoom
        (
            "BV",
            "Beachfront Villa",
            "Butler",
            4100.00m,
            IsSoldOut: false,
            RemainingRoomCount: 2,
            "Ocean",
            "Villa",
            ["Butler", "Private pool"]
        );
    }



    private static ScrapedItinerary Itinerary()
    {
        var leg = new ScrapedLeg
        (
            "XX",
            "123",
            "XX",
            "Main Cabin",
            "Y",
            new DateOnly(2027, 3, 10),
            new TimeOnly(8, 5),
            "HHH",
            new TimeOnly(12, 40),
            "GGG",
            IsOvernight: false
        );

        return new ScrapedItinerary
        (
            912.40m,
            "BV",
            new ScrapedDirection([leg], IsOvernight: false),
            new ScrapedDirection([leg with { DepartureDate = new DateOnly(2027, 3, 17) }], IsOvernight: false)
        );
    }
}
