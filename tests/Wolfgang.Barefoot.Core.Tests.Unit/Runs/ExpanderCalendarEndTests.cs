using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Runs;

/// <summary>
/// A stay whose check-out would fall after the last day the calendar has (issue #896).
/// </summary>
public sealed class ExpanderCalendarEndTests
{
    private static readonly Guid Resort = new(1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly Guid Gateway = new(10, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);



    [Fact]
    public void Expand_when_a_stay_would_end_after_the_last_calendar_day_plans_only_the_stays_that_fit()
    {
        var search = Search(new DateOnly(9999, 12, 23), DateOnly.MaxValue, nightCount: 7);

        var expansion = Expander.Expand([search]);

        Assert.Equal
        (
            [
                new LookupKey(Resort, new DateOnly(9999, 12, 23), new DateOnly(9999, 12, 30), 2, 0, 0),
                new LookupKey(Resort, new DateOnly(9999, 12, 24), DateOnly.MaxValue, 2, 0, 0),
            ],
            expansion.Requests.Select(request => request.Key)
        );
    }



    [Fact]
    public void Expand_when_no_stay_of_the_window_fits_the_calendar_plans_nothing()
    {
        var search = Search(new DateOnly(9999, 12, 25), DateOnly.MaxValue, nightCount: 7);

        var expansion = Expander.Expand([search]);

        Assert.Empty(expansion.Requests);
        Assert.Empty(expansion.Items);
    }



    private static SearchToExpand Search(DateOnly first, DateOnly last, int nightCount)
    {
        return new SearchToExpand
        {
            SearchId = Guid.NewGuid(),
            Resorts = [new ExpandResort(Resort, Gateway)],
            Window = new ResolvedWindow(first, last),
            NightCount = nightCount,
            AdultCount = 2,
            RunOrder = 50,
        };
    }
}
