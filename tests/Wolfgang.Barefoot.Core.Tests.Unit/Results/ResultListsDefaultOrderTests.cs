using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Results;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Results;

public sealed class ResultListsDefaultOrderTests
{
    [Fact]
    public void LatestFirst_when_read_orders_the_run_picker_by_capture_time_the_latest_first()
    {
        Assert.Equal(new PageSort("capturedUtc", IsDescending: true), ResultLists.LatestFirst);
    }



    [Fact]
    public void CheapestFirst_when_read_orders_the_rows_by_total_the_cheapest_first()
    {
        Assert.Equal(new PageSort("totalAmount", IsDescending: false), ResultLists.CheapestFirst);
    }
}
