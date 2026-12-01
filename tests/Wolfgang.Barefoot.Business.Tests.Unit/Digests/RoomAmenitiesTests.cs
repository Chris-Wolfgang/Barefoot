using Wolfgang.Barefoot.Business.Digests;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// A room card names the room's level, view, type and features, in that order (DESIGN §9).
/// </summary>
public sealed class RoomAmenitiesTests
{
    [Fact]
    public void Of_when_the_room_has_everything_names_level_view_type_then_features()
    {
        var parts = RoomAmenities.Of("Club", "ocean", "suite", ["soaking tub", "private pool"]);

        Assert.Equal(["Club level", "ocean view", "suite", "private pool", "soaking tub"], parts);
    }



    [Fact]
    public void Of_when_the_room_has_no_level_view_or_type_leaves_them_out()
    {
        Assert.Equal(["private pool"], RoomAmenities.Of(levelName: null, " ", "", ["private pool"]));
        Assert.Equal(["Butler level"], RoomAmenities.Of(" Butler ", viewName: null, typeName: null, []));
        Assert.Equal(["ocean view"], RoomAmenities.Of(levelName: null, "ocean", typeName: null, []));
        Assert.Equal(["villa"], RoomAmenities.Of(levelName: null, viewName: null, " villa", []));
    }



    [Fact]
    public void Of_when_the_room_has_nothing_is_empty()
    {
        Assert.Empty(RoomAmenities.Of(levelName: null, viewName: null, typeName: null, []));
    }



    [Fact]
    public void Of_when_a_feature_is_named_twice_or_is_blank_shows_each_feature_once()
    {
        var parts = RoomAmenities.Of
        (
            levelName: null,
            viewName: null,
            typeName: null,
            ["Soaking tub", " ", "soaking tub", " balcony "]
        );

        Assert.Equal(["balcony", "Soaking tub"], parts);
    }



    [Fact]
    public void Of_when_the_features_are_null_throws()
    {
        Assert.Throws<ArgumentNullException>("featureNames", () => RoomAmenities.Of("Club", "ocean", "suite", null!));
    }
}
