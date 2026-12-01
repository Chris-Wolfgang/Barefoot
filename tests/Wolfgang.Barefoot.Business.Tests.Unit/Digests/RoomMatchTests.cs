using Wolfgang.Barefoot.Business.Digests;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// A room passes the digest filters when its level, view and type are allowed, it has every
/// required feature, and its resort is not too long a drive away (DESIGN §4).
/// </summary>
public sealed class RoomMatchTests
{
    private static readonly Guid Butler = Id(1);

    private static readonly Guid Club = Id(2);

    private static readonly Guid Ocean = Id(10);

    private static readonly Guid Garden = Id(11);

    private static readonly Guid Villa = Id(20);

    private static readonly Guid Suite = Id(21);

    private static readonly Guid Pool = Id(30);

    private static readonly Guid Tub = Id(31);

    private static readonly Guid Balcony = Id(32);



    [Fact]
    public void Matches_when_no_filter_is_set_lets_every_room_through()
    {
        Assert.True(RoomMatch.Matches(Room(), RoomFilter.None));
        Assert.True(RoomMatch.Matches(new RoomFacts(null, null, null, new HashSet<Guid>(), null), RoomFilter.None));
        Assert.True(RoomMatch.Matches(Room(), new RoomFilter()));
    }



    [Fact]
    public void None_when_read_has_nothing_chosen_and_no_limit()
    {
        Assert.Empty(RoomFilter.None.LevelIds);
        Assert.Empty(RoomFilter.None.ViewIds);
        Assert.Empty(RoomFilter.None.TypeIds);
        Assert.Empty(RoomFilter.None.RequiredFeatureIds);
        Assert.Null(RoomFilter.None.MaxDriveMinutes);
        Assert.Same(RoomFilter.None, RoomFilter.None);
    }



    [Fact]
    public void Matches_when_the_level_is_one_of_those_chosen_passes_and_otherwise_does_not()
    {
        Assert.True(RoomMatch.Matches(Room(), new RoomFilter { LevelIds = Set(Club, Butler) }));
        Assert.False(RoomMatch.Matches(Room(), new RoomFilter { LevelIds = Set(Club) }));
        Assert.False(RoomMatch.Matches(Room() with { LevelId = null }, new RoomFilter { LevelIds = Set(Butler) }));
    }



    [Fact]
    public void Matches_when_the_view_is_one_of_those_chosen_passes_and_otherwise_does_not()
    {
        Assert.True(RoomMatch.Matches(Room(), new RoomFilter { ViewIds = Set(Ocean) }));
        Assert.False(RoomMatch.Matches(Room(), new RoomFilter { ViewIds = Set(Garden) }));
        Assert.False(RoomMatch.Matches(Room() with { ViewId = null }, new RoomFilter { ViewIds = Set(Ocean) }));
    }



    [Fact]
    public void Matches_when_the_type_is_one_of_those_chosen_passes_and_otherwise_does_not()
    {
        Assert.True(RoomMatch.Matches(Room(), new RoomFilter { TypeIds = Set(Suite, Villa) }));
        Assert.False(RoomMatch.Matches(Room(), new RoomFilter { TypeIds = Set(Suite) }));
        Assert.False(RoomMatch.Matches(Room() with { TypeId = null }, new RoomFilter { TypeIds = Set(Villa) }));
    }



    [Fact]
    public void Matches_when_a_value_is_chosen_in_the_wrong_vocabulary_does_not_pass()
    {
        Assert.False(RoomMatch.Matches(Room(), new RoomFilter { LevelIds = Set(Ocean) }));
        Assert.False(RoomMatch.Matches(Room(), new RoomFilter { ViewIds = Set(Villa) }));
        Assert.False(RoomMatch.Matches(Room(), new RoomFilter { TypeIds = Set(Butler) }));
    }



    [Fact]
    public void Matches_when_the_room_has_every_required_feature_passes()
    {
        Assert.True(RoomMatch.Matches(Room(), new RoomFilter { RequiredFeatureIds = Set(Pool) }));
        Assert.True(RoomMatch.Matches(Room(), new RoomFilter { RequiredFeatureIds = Set(Tub, Pool) }));
    }



    [Fact]
    public void Matches_when_the_room_lacks_a_required_feature_does_not_pass()
    {
        Assert.False(RoomMatch.Matches(Room(), new RoomFilter { RequiredFeatureIds = Set(Balcony) }));
        Assert.False(RoomMatch.Matches(Room(), new RoomFilter { RequiredFeatureIds = Set(Pool, Balcony) }));
        Assert.False(RoomMatch.Matches(Room() with { FeatureIds = Set() }, new RoomFilter { RequiredFeatureIds = Set(Pool) }));
    }



    [Theory]
    [InlineData(40, 40, true)]
    [InlineData(40, 39, true)]
    [InlineData(40, 41, false)]
    [InlineData(40, null, true)]
    [InlineData(null, 500, true)]
    [InlineData(0, 0, true)]
    [InlineData(0, 1, false)]
    public void Matches_when_a_drive_limit_is_set_compares_it_with_the_drive_that_is_known(int? limit, int? drive, bool expected)
    {
        var room = Room() with { DriveMinutes = drive };

        Assert.Equal(expected, RoomMatch.Matches(room, new RoomFilter { MaxDriveMinutes = limit }));
    }



    [Fact]
    public void Matches_when_several_filters_are_set_needs_every_one_of_them()
    {
        var filter = new RoomFilter
        {
            LevelIds = Set(Butler),
            ViewIds = Set(Ocean),
            TypeIds = Set(Villa),
            RequiredFeatureIds = Set(Pool),
            MaxDriveMinutes = 60,
        };

        Assert.True(RoomMatch.Matches(Room(), filter));
        Assert.False(RoomMatch.Matches(Room() with { LevelId = Club }, filter));
        Assert.False(RoomMatch.Matches(Room() with { ViewId = Garden }, filter));
        Assert.False(RoomMatch.Matches(Room() with { TypeId = Suite }, filter));
        Assert.False(RoomMatch.Matches(Room() with { FeatureIds = Set(Tub) }, filter));
        Assert.False(RoomMatch.Matches(Room() with { DriveMinutes = 61 }, filter));
    }



    [Fact]
    public void Matches_when_the_room_or_the_filter_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("room", () => RoomMatch.Matches(null!, RoomFilter.None));
        Assert.Throws<ArgumentNullException>("filter", () => RoomMatch.Matches(Room(), null!));
    }



    private static RoomFacts Room()
    {
        return new RoomFacts(Butler, Ocean, Villa, Set(Pool, Tub), DriveMinutes: 25);
    }



    private static HashSet<Guid> Set(params Guid[] ids)
    {
        return [.. ids];
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
