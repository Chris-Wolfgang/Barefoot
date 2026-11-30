using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Scraping;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Catalog;

/// <summary>
/// The room vocabularies are discovered from what a lookup read, never typed in (Barefoot#93).
/// </summary>
public sealed class VocabularyDiscoveryTests
{
    [Fact]
    public void In_when_a_room_has_every_kind_of_value_gives_each_in_the_order_of_its_vocabulary()
    {
        var terms = VocabularyDiscovery.In([Room("Club", "Ocean", "Suite", "Butler", "Balcony")]);

        Assert.Equal
        (
            [
                new VocabularyTerm(VocabularyKind.RoomLevel, "Club"),
                new VocabularyTerm(VocabularyKind.RoomView, "Ocean"),
                new VocabularyTerm(VocabularyKind.RoomType, "Suite"),
                new VocabularyTerm(VocabularyKind.RoomFeature, "Balcony"),
                new VocabularyTerm(VocabularyKind.RoomFeature, "Butler"),
            ],
            terms
        );
    }



    [Fact]
    public void In_when_a_room_has_no_view_no_type_and_no_feature_gives_its_level_alone()
    {
        var terms = VocabularyDiscovery.In([Room("Luxury", view: null, type: null)]);

        Assert.Equal([new VocabularyTerm(VocabularyKind.RoomLevel, "Luxury")], terms);
    }



    [Fact]
    public void In_when_rooms_share_values_gives_each_value_once()
    {
        var terms = VocabularyDiscovery.In
        (
            [
                Room("Club", "Ocean", "Suite", "Butler"),
                Room("Club", "Garden", "Suite", "Butler", "Butler"),
            ]
        );

        Assert.Equal
        (
            [
                new VocabularyTerm(VocabularyKind.RoomLevel, "Club"),
                new VocabularyTerm(VocabularyKind.RoomView, "Garden"),
                new VocabularyTerm(VocabularyKind.RoomView, "Ocean"),
                new VocabularyTerm(VocabularyKind.RoomType, "Suite"),
                new VocabularyTerm(VocabularyKind.RoomFeature, "Butler"),
            ],
            terms
        );
    }



    [Fact]
    public void In_when_the_same_text_is_in_two_vocabularies_gives_it_in_both()
    {
        var terms = VocabularyDiscovery.In([Room("Ocean", "Ocean", type: null)]);

        Assert.Equal
        (
            [new VocabularyTerm(VocabularyKind.RoomLevel, "Ocean"), new VocabularyTerm(VocabularyKind.RoomView, "Ocean")],
            terms
        );
    }



    [Fact]
    public void In_when_values_have_spaces_around_them_takes_them_without()
    {
        var terms = VocabularyDiscovery.In([Room("  Club ", " Ocean", "Suite  ", " Butler ", "Butler")]);

        Assert.Equal
        (
            [
                new VocabularyTerm(VocabularyKind.RoomLevel, "Club"),
                new VocabularyTerm(VocabularyKind.RoomView, "Ocean"),
                new VocabularyTerm(VocabularyKind.RoomType, "Suite"),
                new VocabularyTerm(VocabularyKind.RoomFeature, "Butler"),
            ],
            terms
        );
    }



    [Fact]
    public void In_when_values_are_empty_or_only_spaces_leaves_them_out()
    {
        var terms = VocabularyDiscovery.In([Room("", "   ", "", " ", "")]);

        Assert.Empty(terms);
    }



    [Fact]
    public void In_when_values_differ_only_in_case_takes_them_for_two_values_in_ordinal_order()
    {
        var terms = VocabularyDiscovery.In([Room("club", "Ocean view", type: null), Room("Club", "Ocean View", type: null)]);

        Assert.Equal
        (
            [
                new VocabularyTerm(VocabularyKind.RoomLevel, "Club"),
                new VocabularyTerm(VocabularyKind.RoomLevel, "club"),
                new VocabularyTerm(VocabularyKind.RoomView, "Ocean View"),
                new VocabularyTerm(VocabularyKind.RoomView, "Ocean view"),
            ],
            terms
        );
    }



    [Fact]
    public void In_when_there_are_no_rooms_gives_nothing()
    {
        Assert.Empty(VocabularyDiscovery.In([]));
    }



    [Fact]
    public void In_when_given_no_rooms_throws()
    {
        var thrown = Assert.Throws<ArgumentNullException>(() => VocabularyDiscovery.In(null!));

        Assert.Equal("rooms", thrown.ParamName);
    }



    [Fact]
    public void In_when_a_room_is_null_throws()
    {
        var thrown = Assert.Throws<ArgumentNullException>(() => VocabularyDiscovery.In([null!]));

        Assert.Equal("room", thrown.ParamName);
    }



    private static ScrapedRoom Room(string level, string? view, string? type, params string[] features)
    {
        return new ScrapedRoom
        (
            "CAT",
            "A room",
            level,
            TotalAmount: 1234.56m,
            IsSoldOut: false,
            RemainingRoomCount: null,
            view,
            type,
            features
        );
    }
}
