using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Searches;

/// <summary>
/// A run order is edited as one of five priorities and stored as 1, 25, 50, 75 or 99 (Barefoot#72).
/// </summary>
public sealed class RunPrioritiesTests
{
    [Theory]
    [InlineData(RunPriority.Low, 1)]
    [InlineData(RunPriority.BelowNormal, 25)]
    [InlineData(RunPriority.Normal, 50)]
    [InlineData(RunPriority.AboveNormal, 75)]
    [InlineData(RunPriority.High, 99)]
    public void OrderOf_when_given_a_priority_gives_the_run_order_it_is_stored_as(RunPriority priority, int expected)
    {
        Assert.Equal(expected, RunPriorities.OrderOf(priority));
    }



    [Theory]
    [InlineData(1, RunPriority.Low)]
    [InlineData(25, RunPriority.BelowNormal)]
    [InlineData(50, RunPriority.Normal)]
    [InlineData(75, RunPriority.AboveNormal)]
    [InlineData(99, RunPriority.High)]
    public void PriorityOf_when_given_a_stored_value_gives_its_own_priority(int runOrder, RunPriority expected)
    {
        Assert.Equal(expected, RunPriorities.PriorityOf(runOrder));
    }



    [Theory]
    [InlineData(24, RunPriority.Low)]
    [InlineData(26, RunPriority.BelowNormal)]
    [InlineData(74, RunPriority.Normal)]
    [InlineData(98, RunPriority.AboveNormal)]
    [InlineData(0, RunPriority.Low)]
    [InlineData(150, RunPriority.High)]
    public void PriorityOf_when_given_a_value_between_the_steps_gives_the_step_below_it(int runOrder, RunPriority expected)
    {
        Assert.Equal(expected, RunPriorities.PriorityOf(runOrder));
    }



    [Fact]
    public void OrderOf_when_the_priority_is_not_one_of_the_five_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>("priority", () => RunPriorities.OrderOf((RunPriority)5));
    }



    [Fact]
    public void OrderOf_when_the_normal_priority_is_given_matches_the_run_order_of_a_new_search()
    {
        Assert.Equal(SearchValidator.NormalRunOrder, RunPriorities.OrderOf(RunPriority.Normal));
    }
}
