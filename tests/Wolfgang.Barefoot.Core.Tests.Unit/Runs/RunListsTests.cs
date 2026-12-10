using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Runs;

/// <summary>
/// The history of runs is ordered by when a run was created, the latest first unless the caller
/// says otherwise, and a cursor carries that instant (Barefoot#118; ADR 0012 §5).
/// </summary>
public sealed class RunListsTests
{
    [Fact]
    public void Latest_when_read_orders_by_the_start_latest_first()
    {
        Assert.Equal("-started", RunLists.Latest.Text);
        Assert.Equal(["started"], RunLists.Fields);
    }



    [Fact]
    public void SortValueOf_when_the_instant_has_an_offset_writes_it_in_UTC_and_reads_back_the_same_instant()
    {
        var instant = new DateTimeOffset(2026, 11, 4, 8, 40, 0, 123, TimeSpan.FromHours(2));

        var sortValue = RunLists.SortValueOf(instant);

        Assert.Equal("2026-11-04T06:40:00.1230000+00:00", sortValue);
        Assert.True(RunLists.TryReadSortValue(sortValue, out var read));
        Assert.Equal(instant, read);
        Assert.Equal(TimeSpan.Zero, read.Offset);
    }



    [Theory]
    [InlineData("")]
    [InlineData("not an instant")]
    [InlineData("2026-11-04 06:40:00")]
    public void TryReadSortValue_when_the_value_is_not_a_round_trip_instant_refuses_it(string sortValue)
    {
        Assert.False(RunLists.TryReadSortValue(sortValue, out _));
    }
}
