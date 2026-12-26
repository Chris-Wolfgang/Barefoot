using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Web.Presentation;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Presentation;

/// <summary>
/// The editor refuses a check-in date more than two years after today, as the API does, and shows it
/// on the last check-in date (Barefoot#896).
/// </summary>
public sealed class SearchDraftYearsAheadTests
{
    private static readonly DateOnly Today = new(2026, 12, 26);

    private static readonly SearchDefinition OneTime = new()
    {
        Name = "Far away",
        Brand = Brand.Sandals,
        ResortIds = [Guid.NewGuid()],
        NightCount = 7,
        AdultCount = 2,
        WindowKind = WindowKind.OneTime,
        FirstCheckIn = new DateOnly(2028, 12, 20),
        LastCheckIn = new DateOnly(2028, 12, 26),
    };



    [Fact]
    public void RefusalsFor_when_the_last_check_in_moves_past_two_years_refuses_it_even_for_a_Draft()
    {
        var draft = SearchDraft.Of(OneTime);

        Assert.Empty(draft.RefusalsFor(SearchStatus.Draft, Today));

        draft.LastCheckIn = new DateOnly(2028, 12, 27);

        var refused = Assert.Single(draft.RefusalsFor(SearchStatus.Draft, Today));
        Assert.Same(SearchErrors.WindowTooFarAhead, refused.Code);
        Assert.Equal("LastCheckIn", refused.Field);
        Assert.Empty(draft.LeftOut());
    }



    [Fact]
    public void Of_when_the_API_refuses_a_window_too_far_ahead_names_the_last_check_in()
    {
        Assert.Equal("LastCheckIn", SearchFields.Of(SearchErrors.WindowTooFarAhead.Name));
    }
}
