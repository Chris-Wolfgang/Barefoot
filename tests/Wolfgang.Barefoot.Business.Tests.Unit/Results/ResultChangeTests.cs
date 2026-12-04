using Wolfgang.Barefoot.Business.Results;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Results;

/// <summary>
/// A total is compared with the previous run's total for the same room; a room the previous run
/// did not have is new, and with no previous run nothing is compared (DESIGN §12, Results).
/// </summary>
public sealed class ResultChangeTests
{
    [Theory]
    [InlineData(4100.50, 4300.75, -200.25)]
    [InlineData(4300.75, 4100.50, 200.25)]
    [InlineData(4100.50, 4100.50, 0)]
    public void Since_when_the_previous_run_had_the_room_is_the_total_less_the_previous_total
    (
        double total,
        double previous,
        double expected
    )
    {
        var change = ResultChange.Since((decimal)total, (decimal)previous);

        Assert.Equal((decimal)expected, change.Amount);
        Assert.False(change.IsNew);
    }



    [Fact]
    public void Since_when_the_previous_run_did_not_have_the_room_is_new_with_no_amount()
    {
        var change = ResultChange.Since(4100.50m, previousAmount: null);

        Assert.Null(change.Amount);
        Assert.True(change.IsNew);
    }



    [Fact]
    public void None_when_read_has_no_amount_and_is_not_new()
    {
        Assert.Null(ResultChange.None.Amount);
        Assert.False(ResultChange.None.IsNew);
    }
}
