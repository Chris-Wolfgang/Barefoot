using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Web.Components.Editing;
using Wolfgang.Barefoot.Web.Presentation;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components.Editing;

/// <summary>
/// The digest filters of the search editor (Barefoot#68): the room values to tick, a stale one greyed and
/// kept, and the limits, the flight ones only with flights.
/// </summary>
public sealed class DigestFiltersTests : ShellContext
{
    private static readonly VocabularyValueResponse Club = Value(VocabularyKind.RoomLevel, "Club");

    private static readonly VocabularyValueResponse Premium = Value(VocabularyKind.RoomLevel, "Premium") with { IsStale = true, RunsSinceSeenCount = 6 };

    private static readonly VocabularyValueResponse Oceanview = Value(VocabularyKind.RoomView, "Oceanview");

    private static readonly VocabularyValueResponse Suite = Value(VocabularyKind.RoomType, "Suite");

    private static readonly VocabularyValueResponse Pool = Value(VocabularyKind.RoomFeature, "Private pool");

    private readonly SearchDraft _draft = SearchDraft.Of(EditorData.Stored with { RoomLevelIds = [Premium.Id], MustHaveFeatureIds = [] });

    private IReadOnlyList<VocabularyValueResponse> _vocabulary = [Club, Premium, Oceanview, Suite, Pool];

    private Dictionary<string, string> _errors = new(StringComparer.Ordinal);

    private int _changeCount;



    [Fact]
    public void Render_when_values_are_known_shows_each_under_its_filter_with_a_stale_one_greyed_and_noted()
    {
        var filters = Show();

        Assert.Equal(["Room level", "Room view", "Room type", "Must have"], filters.FindAll("legend").Select(legend => legend.TextContent));
        Assert.Equal(["Club", "Premium", "Oceanview", "Suite", "Private pool"], filters.FindComponents<FluentCheckbox>().Select(box => box.Instance.Label));
        Assert.True(filters.Field<FluentCheckbox>("Premium").Value);
        Assert.False(filters.Field<FluentCheckbox>("Club").Value);

        var stale = Assert.Single(filters.FindAll(".filters-stale"));
        Assert.Equal("not seen in 6 runs", stale.QuerySelector(".editor-note")!.TextContent);
        Assert.Contains("Premium", stale.InnerHtml, StringComparison.Ordinal);
        Assert.Contains("A room is shown only when it has every one ticked.", filters.Markup, StringComparison.Ordinal);
    }



    [Fact]
    public void Render_when_no_values_are_known_yet_says_so_for_each_filter()
    {
        _vocabulary = [];

        var filters = Show();

        Assert.Equal(4, filters.FindAll("p.editor-hint").Count(hint => hint.TextContent.StartsWith("None found yet.", StringComparison.Ordinal)));
        Assert.Empty(filters.FindComponents<FluentCheckbox>());
    }



    [Fact]
    public async Task Tick_when_a_value_is_ticked_or_cleared_changes_its_filter()
    {
        var filters = Show();

        await filters.TickAsync("Oceanview", isTicked: true);
        await filters.TickAsync("Private pool", isTicked: true);
        await filters.TickAsync("Premium", isTicked: false);

        var definition = _draft.ToDefinition();
        Assert.Equal([Oceanview.Id], definition.RoomViewIds.Skip(1));
        Assert.Equal([Pool.Id], definition.MustHaveFeatureIds);
        Assert.Empty(definition.RoomLevelIds);
        Assert.Equal(3, _changeCount);
    }



    [Fact]
    public async Task Enter_when_the_limits_are_entered_holds_them_in_the_search_units()
    {
        var filters = Show();
        Assert.Equal(["9000", "90", "10", "1"], filters.FindComponents<FluentTextInput>().Select(field => field.Instance.Value));

        await filters.EnterAsync("Max total price ($)", 7500);
        await filters.EnterAsync("Max drive to resort (minutes)", 60);
        await filters.EnterAsync("Max flight time (hours)", 8);
        await filters.EnterAsync("Max stops", 0);

        var definition = _draft.ToDefinition();
        Assert.Equal((7500m, 60, 480, 0), (definition.MaxTotalAmount, definition.MaxDriveMinutes, definition.MaxFlightMinutes, definition.MaxStopCount));
        Assert.Equal(4, _changeCount);
    }



    [Fact]
    public async Task Render_when_flights_are_off_shows_the_drive_and_not_the_flight_limits()
    {
        _draft.IncludeFlights(isIncluded: false);

        var filters = Show();

        Assert.Equal(["Max total price ($)", "Max drive to resort (minutes)"], filters.FindComponents<FluentTextInput>().Select(field => field.Instance.Label));
        Assert.Contains("so it applies with or without flights", filters.Markup, StringComparison.Ordinal);

        await filters.EnterAsync("Max drive to resort (minutes)", 45);

        Assert.Equal(45, _draft.ToDefinition().MaxDriveMinutes);
    }



    [Theory]
    [InlineData("MaxTotalAmount", "Max total price ($)")]
    [InlineData("MaxDriveMinutes", "Max drive to resort (minutes)")]
    [InlineData("MaxFlightMinutes", "Max flight time (hours)")]
    [InlineData("MaxStopCount", "Max stops")]
    public void Error_when_a_limit_is_wrong_is_shown_at_its_field_alone(string field, string label)
    {
        _errors = new Dictionary<string, string>(StringComparer.Ordinal) { [field] = "It is wrong." };

        var filters = Show();

        var wrong = Assert.Single(filters.FindComponents<FluentTextInput>(), shown => shown.Instance.Message is not null).Instance;
        Assert.Equal((label, "It is wrong."), (wrong.Label, wrong.Message));
        Assert.Empty(filters.FindAll(".editor-error"));
    }



    [Fact]
    public void Error_when_a_filter_is_wrong_is_shown_over_its_values()
    {
        _errors = new Dictionary<string, string>(StringComparer.Ordinal) { ["RoomViewIds"] = "A value is chosen twice." };

        var filters = Show();

        var error = Assert.Single(filters.FindAll(".editor-error"));
        Assert.Equal("Room view", error.ParentElement!.QuerySelector("legend")!.TextContent);
    }



    private IRenderedComponent<DigestFilters> Show()
    {
        return Render<DigestFilters>
        (
            parameters => parameters
                .Add(filters => filters.Draft, _draft)
                .Add(filters => filters.Vocabulary, _vocabulary)
                .Add(filters => filters.Errors, _errors)
                .Add(filters => filters.OnChanged, EventCallback.Factory.Create(this, () => _changeCount++))
        );
    }



    private static VocabularyValueResponse Value(VocabularyKind kind, string text)
    {
        return new VocabularyValueResponse(Guid.NewGuid(), kind, text, DateTimeOffset.UnixEpoch, RunsSinceSeenCount: 0, IsStale: false, SearchCount: null);
    }
}
