using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.PriceHistory;

namespace Wolfgang.Barefoot.Core.Tests.Unit.PriceHistory;

public sealed class PriceHistoryErrorsTests
{
    [Fact]
    public void ResortNotSearched_when_formatted_is_a_404_error_that_names_the_search_and_the_resort()
    {
        Assert.Equal("price_history.resort_not_searched", PriceHistoryErrors.ResortNotSearched.Name);
        Assert.Equal(404, PriceHistoryErrors.ResortNotSearched.Status);
        Assert.Equal(ErrorSeverity.Error, PriceHistoryErrors.ResortNotSearched.Severity);
        Assert.Equal("Search 3 does not look at resort 5.", PriceHistoryErrors.ResortNotSearched.Format(3, 5));
    }
}
