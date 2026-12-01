using Wolfgang.Barefoot.Business.Digests;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// A digest says that a resort was skipped and how many lookups completed, never why
/// (DESIGN §9; Barefoot#103).
/// </summary>
public sealed class DigestNoticesTests
{
    [Fact]
    public void OfflineResort_when_given_a_resort_says_it_was_skipped_and_stays_in_the_search()
    {
        Assert.Equal
        (
            "Example Cove is offline on the booking site and was skipped. It stays in your search.",
            DigestNotices.OfflineResort("Example Cove")
        );
    }



    [Fact]
    public void OfflineResort_when_the_name_is_missing_throws()
    {
        Assert.Throws<ArgumentException>("resortName", () => DigestNotices.OfflineResort(" "));
        Assert.Throws<ArgumentNullException>("resortName", () => DigestNotices.OfflineResort(null!));
    }



    [Fact]
    public void Completion_when_the_search_includes_flights_counts_both_kinds_of_lookup()
    {
        Assert.Equal
        (
            "58 of 58 room lookups and 58 of 58 flight lookups completed.",
            DigestNotices.Completion(58, 58, 58, 58)
        );
        Assert.Equal
        (
            "11 of 14 room lookups and 0 of 2 flight lookups completed.",
            DigestNotices.Completion(11, 14, 0, 2)
        );
    }



    [Fact]
    public void Completion_when_the_search_includes_no_flights_counts_the_room_lookups_alone()
    {
        Assert.Equal("11 of 14 room lookups completed.", DigestNotices.Completion(11, 14, 0, 0));
        Assert.Equal("0 of 0 room lookups completed.", DigestNotices.Completion(0, 0, 0, 0));
    }



    [Fact]
    public void Completion_when_one_lookup_was_wanted_uses_the_singular()
    {
        Assert.Equal("1 of 1 room lookup and 0 of 1 flight lookup completed.", DigestNotices.Completion(1, 1, 0, 1));
        Assert.Equal("0 of 1 room lookup completed.", DigestNotices.Completion(0, 1, 0, 0));
    }



    [Fact]
    public void Completion_when_a_count_is_large_writes_it_without_separators_in_any_culture()
    {
        var culture = Thread.CurrentThread.CurrentCulture;

        try
        {
            Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");

            Assert.Equal("1200 of 1500 room lookups completed.", DigestNotices.Completion(1200, 1500, 0, 0));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = culture;
        }
    }



    [Theory]
    [InlineData(-1, 5, 0, 0, "roomsDoneCount")]
    [InlineData(6, 5, 0, 0, "roomsDoneCount")]
    [InlineData(1, 5, -1, 2, "flightsDoneCount")]
    [InlineData(1, 5, 3, 2, "flightsDoneCount")]
    [InlineData(1, 5, 1, 0, "flightsDoneCount")]
    public void Completion_when_a_count_is_not_possible_throws
    (
        int roomsDone,
        int rooms,
        int flightsDone,
        int flights,
        string parameter
    )
    {
        Assert.Throws<ArgumentOutOfRangeException>(parameter, () => DigestNotices.Completion(roomsDone, rooms, flightsDone, flights));
    }
}
