using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Web.Presentation;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Presentation;

/// <summary>
/// The room values of one digest filter (Barefoot#68; DESIGN §7): those of its vocabulary, a stale one
/// noted with how long it has gone unseen and never left out.
/// </summary>
public sealed class FilterChoiceTests
{
    [Fact]
    public void Of_when_values_of_several_kinds_are_known_gives_those_of_the_kind_in_order()
    {
        var club = Value(VocabularyKind.RoomLevel, "Club");
        var butler = Value(VocabularyKind.RoomLevel, "Butler");
        VocabularyValueResponse[] vocabulary = [club, Value(VocabularyKind.RoomView, "Oceanview"), butler];

        var choices = FilterChoice.Of(vocabulary, VocabularyKind.RoomLevel, [butler.Id, Guid.NewGuid()]);

        Assert.Equal
        (
            [
                new FilterChoice(club.Id, "Club", null, IsChosen: false),
                new FilterChoice(butler.Id, "Butler", null, IsChosen: true),
            ],
            choices
        );
    }



    [Theory]
    [InlineData(1, "not seen in 1 run")]
    [InlineData(6, "not seen in 6 runs")]
    public void Of_when_a_value_is_stale_keeps_it_and_says_how_many_runs_missed_it(int runCount, string note)
    {
        var premium = Value(VocabularyKind.RoomLevel, "Premium") with { IsStale = true, RunsSinceSeenCount = runCount };

        var choice = Assert.Single(FilterChoice.Of([premium], VocabularyKind.RoomLevel, [premium.Id]));

        Assert.Equal(new FilterChoice(premium.Id, "Premium", note, IsChosen: true), choice);
    }



    [Fact]
    public void Of_when_a_value_was_missed_by_runs_but_is_not_stale_has_no_note()
    {
        var club = Value(VocabularyKind.RoomLevel, "Club") with { RunsSinceSeenCount = 2 };

        Assert.Null(Assert.Single(FilterChoice.Of([club], VocabularyKind.RoomLevel, [])).StaleNote);
    }



    private static VocabularyValueResponse Value(VocabularyKind kind, string text)
    {
        return new VocabularyValueResponse(Guid.NewGuid(), kind, text, DateTimeOffset.UnixEpoch, RunsSinceSeenCount: 0, IsStale: false, SearchCount: null);
    }
}
