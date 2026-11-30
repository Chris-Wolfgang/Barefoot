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
    public void InProgress_when_formatted_says_that_a_worker_is_on_a_run()
    {
        Assert.Equal
        (
            "A worker is working on a run at this moment. Start a new run when it has finished.",
            RunErrors.InProgress.Format()
        );
    }
}
