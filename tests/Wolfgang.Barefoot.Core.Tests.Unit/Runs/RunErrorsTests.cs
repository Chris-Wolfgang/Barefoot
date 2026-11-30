using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Runs;

public sealed class RunErrorsTests
{
    [Fact]
    public void InProgress_when_read_is_the_409_of_ADR_0019()
    {
        Assert.Equal("run.in_progress", RunErrors.InProgress.Name);
        Assert.Equal(409, RunErrors.InProgress.Status);
        Assert.Equal(ErrorSeverity.Error, RunErrors.InProgress.Severity);
        Assert.Equal(0, RunErrors.InProgress.ArgumentCount);
    }



    [Fact]
    public void NotFound_when_read_is_a_404_that_names_the_run()
    {
        Assert.Equal("run.not_found", RunErrors.NotFound.Name);
        Assert.Equal(404, RunErrors.NotFound.Status);
        Assert.Equal("There is no run 7.", RunErrors.NotFound.Format(7));
    }



    [Fact]
    public void NotInProgress_when_read_is_a_409_that_names_the_run()
    {
        Assert.Equal("run.not_in_progress", RunErrors.NotInProgress.Name);
        Assert.Equal(409, RunErrors.NotInProgress.Status);
        Assert.Equal("The run 7 is not in progress.", RunErrors.NotInProgress.Format(7));
    }



    [Fact]
    public void InProgress_when_formatted_says_that_a_worker_is_on_a_run()
    {
        Assert.Equal
        (
            "A worker is working on a run at this moment. Start a new run when it has finished.",
            RunErrors.InProgress.Format()
        );
    }
}
