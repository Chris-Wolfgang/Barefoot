using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Web.Presentation;
using Wolfgang.Barefoot.Web.Tests.Unit.Components.Editing;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Presentation;

/// <summary>
/// The digest filters of a search while it is edited (Barefoot#68; DESIGN §4): read, changed and given back,
/// and the flight-only ones kept while flights are off.
/// </summary>
public sealed class SearchDraftFilterTests
{
    [Fact]
    public void Of_when_a_search_is_read_holds_its_filters_and_gives_them_back_unchanged()
    {
        var stored = EditorData.Stored;

        var draft = SearchDraft.Of(stored);

        Assert.Equal(stored.RoomLevelIds, draft.FilterOf(VocabularyKind.RoomLevel));
        Assert.Equal(stored.RoomViewIds, draft.FilterOf(VocabularyKind.RoomView));
        Assert.Equal(stored.RoomTypeIds, draft.FilterOf(VocabularyKind.RoomType));
        Assert.Equal(stored.MustHaveFeatureIds, draft.FilterOf(VocabularyKind.RoomFeature));
        Assert.Equal((9000m, 90, 600, 1), (draft.MaxTotalAmount, draft.MaxDriveMinutes, draft.MaxFlightMinutes, draft.MaxStopCount));
        Assert.False(draft.HasChanges);
    }



    [Theory]
    [InlineData(VocabularyKind.RoomLevel)]
    [InlineData(VocabularyKind.RoomView)]
    [InlineData(VocabularyKind.RoomType)]
    [InlineData(VocabularyKind.RoomFeature)]
    public void ChooseFilterValue_when_ticked_and_cleared_changes_only_its_own_filter(VocabularyKind kind)
    {
        var draft = SearchDraft.Of(EditorData.Stored);
        var before = FiltersOf(draft.ToDefinition());
        var added = Guid.NewGuid();
        var kept = draft.FilterOf(kind)[0];

        draft.ChooseFilterValue(kind, added, isChosen: true);
        draft.ChooseFilterValue(kind, added, isChosen: true);

        Assert.Equal([kept, added], draft.FilterOf(kind));
        Assert.True(draft.HasChanges);
        var after = FiltersOf(draft.ToDefinition());
        Assert.Equal([kept, added], after[(int)kind]);
        Assert.Equal(before.Where((_, index) => index != (int)kind), after.Where((_, index) => index != (int)kind));

        draft.ChooseFilterValue(kind, kept, isChosen: false);
        draft.ChooseFilterValue(kind, added, isChosen: false);

        Assert.Empty(FiltersOf(draft.ToDefinition())[(int)kind]);
    }



    [Fact]
    public void ToDefinition_when_the_limits_are_changed_carries_them()
    {
        var draft = SearchDraft.Of(EditorData.Stored);

        draft.MaxTotalAmount = 7500;
        draft.MaxDriveMinutes = null;
        draft.MaxFlightMinutes = 480;
        draft.MaxStopCount = 0;

        var definition = draft.ToDefinition();
        Assert.Equal((7500m, (int?)null, 480, 0), (definition.MaxTotalAmount, definition.MaxDriveMinutes, definition.MaxFlightMinutes, definition.MaxStopCount));
        Assert.True(draft.HasChanges);
    }



    [Fact]
    public void ToDefinition_when_flights_are_off_leaves_out_the_flight_limits_and_keeps_the_drive()
    {
        var draft = SearchDraft.Of(EditorData.Stored);

        draft.IncludeFlights(isIncluded: false);

        var without = draft.ToDefinition();
        Assert.Equal(((int?)null, (int?)null, 90), (without.MaxFlightMinutes, without.MaxStopCount, without.MaxDriveMinutes));
        Assert.Equal((600, 1), (draft.MaxFlightMinutes, draft.MaxStopCount));

        draft.IncludeFlights(isIncluded: true);

        var with = draft.ToDefinition();
        Assert.Equal((600, 1), (with.MaxFlightMinutes, with.MaxStopCount));
        Assert.False(draft.HasChanges);
    }



    [Fact]
    public void FilterOf_when_the_kind_is_no_vocabulary_throws()
    {
        var draft = SearchDraft.Of(EditorData.Stored);

        Assert.Throws<KeyNotFoundException>(() => draft.FilterOf((VocabularyKind)9));
        Assert.Throws<KeyNotFoundException>(() => draft.ChooseFilterValue((VocabularyKind)9, Guid.NewGuid(), isChosen: true));
    }



    /// <summary>The four room filters, in the order of <see cref="VocabularyKind"/>.</summary>
    private static IReadOnlyList<Guid>[] FiltersOf(SearchDefinition definition)
    {
        return [definition.RoomLevelIds, definition.RoomViewIds, definition.RoomTypeIds, definition.MustHaveFeatureIds];
    }
}
