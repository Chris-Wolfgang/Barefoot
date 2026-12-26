using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Web.Presentation;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Presentation;

/// <summary>
/// The mapping between the editor's fields and a search's definition, and the rules of the fields that
/// depend on another (DESIGN §12, Search editor; Barefoot#65).
/// </summary>
public sealed class SearchDraftTests
{
    private static readonly DateOnly Today = new(2026, 1, 14);

    private static readonly Guid Resort = Guid.NewGuid();

    private static readonly Guid Airport = Guid.NewGuid();

    private static readonly SearchDefinition Recurring = new()
    {
        Name = "Spring",
        Brand = Brand.Sandals,
        ResortIds = [Resort, Guid.NewGuid()],
        NightCount = 7,
        AdultCount = 2,
        WindowKind = WindowKind.Recurring,
        RecurringFirstMonth = 12,
        RecurringFirstDay = 20,
        RecurringLastMonth = 1,
        RecurringLastDay = 10,
    };

    private static readonly SearchDefinition Everything = Recurring with
    {
        Brand = Brand.Beaches,
        ChildCount = 2,
        InfantCount = 1,
        IncludeFlights = true,
        Cabin = Cabin.Business,
        DepartureAirportIds = [Airport, Guid.NewGuid()],
        RoomLevelIds = [Guid.NewGuid()],
        RoomViewIds = [Guid.NewGuid()],
        RoomTypeIds = [Guid.NewGuid()],
        MustHaveFeatureIds = [Guid.NewGuid()],
        MaxTotalAmount = 9000.50m,
        MaxDriveMinutes = 90,
        MaxFlightMinutes = 600,
        MaxStopCount = 0,
        RecipientIds = [Guid.NewGuid()],
        RunOrder = 99,
    };

    private static readonly SearchDefinition OneTime = Recurring with
    {
        WindowKind = WindowKind.OneTime,
        RecurringFirstMonth = null,
        RecurringFirstDay = null,
        RecurringLastMonth = null,
        RecurringLastDay = null,
        FirstCheckIn = new DateOnly(2027, 2, 15),
        LastCheckIn = new DateOnly(2027, 3, 15),
    };

    private static readonly SearchDefinition Bare = new()
    {
        Name = "Idea",
        Brand = Brand.NotSet,
        NightCount = 0,
        AdultCount = 0,
        WindowKind = WindowKind.NotSet,
    };



    /// <summary>A definition of each shape a stored search can have.</summary>
    public static TheoryData<SearchDefinition> Shapes => new()
    {
        Recurring,
        Everything,
        OneTime,
        Bare,
        Bare with { ChildCount = 1, InfantCount = 1, RecurringFirstMonth = 2, FirstCheckIn = new DateOnly(2027, 2, 15), IncludeFlights = true },
    };



    [Theory]
    [MemberData(nameof(Shapes))]
    public void ToDefinition_when_nothing_was_changed_loses_nothing(SearchDefinition definition)
    {
        var draft = SearchDraft.Of(definition);

        Assert.Equal(TextOf(definition), TextOf(draft.ToDefinition()));
        Assert.False(draft.HasChanges);
    }



    [Fact]
    public void ToDefinition_when_the_form_changed_keeps_what_it_has_no_field_for()
    {
        var draft = SearchDraft.Of(Everything);

        draft.Name = "Summer";
        draft.NightCount = 5;
        draft.AdultCount = 3;
        draft.ChildCount = null;
        draft.InfantCount = null;
        draft.Cabin = Cabin.First;

        var expected = Everything with { Name = "Summer", NightCount = 5, AdultCount = 3, ChildCount = 0, InfantCount = 0, Cabin = Cabin.First };
        Assert.Equal(TextOf(expected), TextOf(draft.ToDefinition()));
        Assert.True(draft.HasChanges);
    }



    [Fact]
    public void Of_when_a_count_was_left_out_shows_an_empty_field()
    {
        var draft = SearchDraft.Of(Bare);

        Assert.Null(draft.NightCount);
        Assert.Null(draft.AdultCount);
        Assert.Equal(0, draft.ToDefinition().NightCount);
        Assert.Equal(0, draft.ToDefinition().AdultCount);
    }



    [Fact]
    public void New_when_made_starts_with_the_party_of_the_profile()
    {
        var draft = SearchDraft.New(Owner(adults: 3, children: 2, infants: 1));

        Assert.Equal(3, draft.AdultCount);
        Assert.Equal(Brand.Sandals, draft.Brand);
        Assert.Equal(WindowKind.Recurring, draft.WindowKind);
        Assert.Null(draft.NightCount);
        Assert.False(draft.IncludesFlights);
        Assert.False(draft.HasChanges);
        Assert.Equal((0, 0), (draft.ToDefinition().ChildCount, draft.ToDefinition().InfantCount));

        draft.ChooseBrand(Brand.Beaches);

        Assert.Equal((2, 1), (draft.ToDefinition().ChildCount, draft.ToDefinition().InfantCount));
    }



    [Fact]
    public void ToDefinition_when_the_name_was_emptied_holds_an_empty_one()
    {
        var draft = SearchDraft.Of(Recurring);

        draft.Name = null;

        Assert.Equal(string.Empty, draft.ToDefinition().Name);
    }



    [Fact]
    public void WindowKind_when_changed_sends_only_the_values_of_the_kind_and_keeps_the_others()
    {
        var draft = SearchDraft.Of(Recurring);

        draft.WindowKind = WindowKind.OneTime;
        draft.FirstCheckIn = OneTime.FirstCheckIn;
        draft.LastCheckIn = OneTime.LastCheckIn;

        Assert.Equal(TextOf(OneTime with { ResortIds = Recurring.ResortIds }), TextOf(draft.ToDefinition()));

        draft.WindowKind = WindowKind.Recurring;

        Assert.Equal(TextOf(Recurring), TextOf(draft.ToDefinition()));
        Assert.Equal(OneTime.FirstCheckIn, draft.FirstCheckIn);
    }



    [Fact]
    public void ChooseBrand_when_it_becomes_Sandals_leaves_the_children_out_and_keeps_them_for_Beaches()
    {
        var draft = SearchDraft.Of(Everything);
        Assert.True(draft.TakesChildren);

        draft.ChooseBrand(Brand.Sandals);

        Assert.False(draft.TakesChildren);
        Assert.Equal((0, 0), (draft.ToDefinition().ChildCount, draft.ToDefinition().InfantCount));

        draft.ChooseBrand(Brand.Beaches);

        Assert.Equal((2, 1), (draft.ToDefinition().ChildCount, draft.ToDefinition().InfantCount));
    }



    [Fact]
    public void ChooseBrand_when_changed_sets_the_other_brands_resorts_aside_and_brings_them_back()
    {
        var draft = SearchDraft.Of(Recurring);
        var beaches = Guid.NewGuid();

        draft.ChooseBrand(Brand.Sandals);
        Assert.Equal(Recurring.ResortIds, draft.ResortIds);

        draft.ChooseBrand(Brand.Beaches);
        Assert.Empty(draft.ResortIds);
        draft.ChooseResort(beaches, isChosen: true);

        draft.ChooseBrand(Brand.Sandals);
        Assert.Equal(Recurring.ResortIds, draft.ResortIds);

        draft.ChooseBrand(Brand.Beaches);
        Assert.Equal([beaches], draft.ResortIds);
    }



    [Fact]
    public void ChooseBrand_when_there_was_none_keeps_the_resorts()
    {
        var draft = SearchDraft.Of(Bare with { ResortIds = [Resort] });

        draft.ChooseBrand(Brand.Beaches);

        Assert.Equal([Resort], draft.ResortIds);
        Assert.Equal(Brand.Beaches, draft.ToDefinition().Brand);
    }



    [Fact]
    public void ChooseResort_when_chosen_twice_holds_it_once_and_when_taken_out_not_at_all()
    {
        var draft = SearchDraft.Of(Bare);

        draft.ChooseResort(Resort, isChosen: true);
        draft.ChooseResort(Resort, isChosen: true);

        Assert.Equal([Resort], draft.ToDefinition().ResortIds);

        draft.ChooseResort(Resort, isChosen: false);

        Assert.Empty(draft.ToDefinition().ResortIds);
    }



    [Fact]
    public void ChooseAirport_when_taken_out_leaves_the_rest()
    {
        var draft = SearchDraft.Of(Everything);

        draft.ChooseAirport(Airport, isChosen: false);

        Assert.Equal([Everything.DepartureAirportIds[1]], draft.ToDefinition().DepartureAirportIds);
    }



    [Fact]
    public void IncludeFlights_when_turned_off_leaves_the_flight_values_out_and_back_on_restores_them()
    {
        var draft = SearchDraft.Of(Everything);

        draft.IncludeFlights(false);

        var without = draft.ToDefinition();
        Assert.False(without.IncludeFlights);
        Assert.Null(without.Cabin);
        Assert.Empty(without.DepartureAirportIds);
        Assert.Null(without.MaxFlightMinutes);
        Assert.Empty(draft.RefusalsFor(SearchStatus.Active, Today));

        draft.IncludeFlights(true);

        Assert.Equal(TextOf(Everything), TextOf(draft.ToDefinition()));
    }



    [Fact]
    public void IncludeFlights_when_turned_on_without_a_cabin_starts_in_economy()
    {
        var draft = SearchDraft.Of(Recurring);
        draft.IncludeFlights(false);
        Assert.Null(draft.Cabin);

        draft.IncludeFlights(true);

        Assert.Equal(Cabin.Economy, draft.Cabin);
        Assert.True(draft.IncludesFlights);
        Assert.Equal(["DepartureAirportIds"], draft.LeftOut().Select(failure => failure.Field));
    }



    [Fact]
    public void RefusalsFor_when_a_new_search_has_only_a_name_lets_a_draft_be_saved()
    {
        var draft = SearchDraft.New(Owner(adults: 2));

        Assert.Equal(["Name"], draft.RefusalsFor(SearchStatus.Draft, Today).Select(failure => failure.Field));

        draft.Name = "Idea";

        Assert.Empty(draft.RefusalsFor(SearchStatus.Draft, Today));
        Assert.Equal
        (
            ["ResortIds", "NightCount", "RecurringFirstMonth", "RecurringFirstDay", "RecurringLastMonth", "RecurringLastDay"],
            draft.LeftOut().Select(failure => failure.Field)
        );
        Assert.Equal(draft.LeftOut(), draft.RefusalsFor(SearchStatus.Active, Today));
    }



    [Fact]
    public void AfterSaving_when_nothing_was_typed_meanwhile_is_what_the_API_stored()
    {
        var draft = SearchDraft.Of(Recurring);
        draft.Name = " Summer ";
        draft.AdultCount = null;

        var after = draft.AfterSaving(draft.ToDefinition(), Recurring with { Name = "Summer", AdultCount = 2 });

        Assert.Equal("Summer", after.Name);
        Assert.Equal(2, after.AdultCount);
        Assert.False(after.HasChanges);
    }



    [Fact]
    public void AfterSaving_when_the_person_typed_on_keeps_the_newer_changes()
    {
        var draft = SearchDraft.Of(Recurring);
        draft.Name = "Summer";
        var sent = draft.ToDefinition();
        draft.NightCount = 10;

        var after = draft.AfterSaving(sent, sent);

        Assert.Equal(10, after.NightCount);
        Assert.True(after.HasChanges);

        after.NightCount = 7;

        Assert.False(after.HasChanges);
    }



    private static string TextOf(SearchDefinition definition)
    {
        return JsonSerializer.Serialize(definition, ContractsJson.Default.SearchDefinition);
    }



    private static UserResponse Owner(int adults, int children = 0, int infants = 0)
    {
        return new UserResponse
        (
            Guid.NewGuid(), "Alice", "alice@example.com", UserRole.Editor, 0, 10, DateTimeOffset.UnixEpoch, 1, DateTimeOffset.UnixEpoch,
            CanOwnSearch: true, TimeZoneId: null, adults, children, infants, SessionsValidAfterUtc: null, 1
        );
    }
}
