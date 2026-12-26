using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Searches;

/// <summary>
/// What a Draft may leave out, and what is refused in every status (Barefoot#65).
/// </summary>
public sealed class SearchCompletenessTests
{
    private static readonly DateOnly Today = new(2026, 1, 14);

    private static readonly SearchDefinition Complete = new()
    {
        Name = "Spring",
        Brand = Brand.Sandals,
        ResortIds = [Guid.NewGuid()],
        NightCount = 7,
        AdultCount = 2,
        WindowKind = WindowKind.Recurring,
        RecurringFirstMonth = 2,
        RecurringFirstDay = 15,
        RecurringLastMonth = 3,
        RecurringLastDay = 15,
        IncludeFlights = true,
        Cabin = Cabin.Economy,
        DepartureAirportIds = [Guid.NewGuid()],
    };



    /// <summary>One definition for each thing that can be left out, and the field it leaves out.</summary>
    public static TheoryData<SearchDefinition, string> LeavingOut => new()
    {
        { Complete with { Brand = Brand.NotSet }, "Brand" },
        { Complete with { ResortIds = [] }, "ResortIds" },
        { Complete with { NightCount = 0 }, "NightCount" },
        { Complete with { AdultCount = 0 }, "AdultCount" },
        { Complete with { RecurringLastDay = null }, "RecurringLastDay" },
        { Complete with { WindowKind = WindowKind.NotSet }, "WindowKind" },
        { Complete with { Cabin = null }, "Cabin" },
        { Complete with { DepartureAirportIds = [] }, "DepartureAirportIds" },
    };



    /// <summary>One definition for each value that is given and wrong where nothing would only be missing.</summary>
    public static TheoryData<SearchDefinition, string> Wrong => new()
    {
        { Complete with { Name = " " }, "Name" },
        { Complete with { Brand = (Brand)9 }, "Brand" },
        { Complete with { NightCount = -1 }, "NightCount" },
        { Complete with { AdultCount = -1 }, "AdultCount" },
        { Complete with { WindowKind = (WindowKind)9 }, "WindowKind" },
        { Complete with { ChildCount = 1 }, "ChildCount" },
    };



    [Theory]
    [MemberData(nameof(LeavingOut))]
    public void RefusalsOf_when_something_is_left_out_refuses_it_only_when_it_is_not_a_draft(SearchDefinition definition, string field)
    {
        Assert.Empty(SearchCompleteness.RefusalsOf(definition, SearchStatus.Draft, Today));
        Assert.Equal([field], SearchCompleteness.RefusalsOf(definition, SearchStatus.Active, Today).Select(failure => failure.Field));
        Assert.Equal([field], SearchCompleteness.RefusalsOf(definition, SearchStatus.Inactive, Today).Select(failure => failure.Field));
        Assert.Equal([field], SearchCompleteness.LeftOutOf(definition).Select(failure => failure.Field));
    }



    [Theory]
    [MemberData(nameof(Wrong))]
    public void RefusalsOf_when_a_value_is_wrong_refuses_it_in_a_draft_too(SearchDefinition definition, string field)
    {
        Assert.Equal([field], SearchCompleteness.RefusalsOf(definition, SearchStatus.Draft, Today).Select(failure => failure.Field));
        Assert.Empty(SearchCompleteness.LeftOutOf(definition));
    }



    [Fact]
    public void RefusalsOf_when_the_search_is_complete_refuses_nothing()
    {
        Assert.Empty(SearchCompleteness.RefusalsOf(Complete, SearchStatus.Active, Today));
        Assert.Empty(SearchCompleteness.LeftOutOf(Complete));
    }
}
