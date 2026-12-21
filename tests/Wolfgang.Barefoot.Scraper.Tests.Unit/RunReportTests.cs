using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Hosting;

namespace Wolfgang.Barefoot.Scraper.Tests.Unit;

/// <summary>
/// <see cref="RunReport"/>: the exit code of a run (ADR 0007) and what the verb writes; and the two
/// places <see cref="Program"/> fills in for the host.
/// </summary>
public sealed class RunReportTests
{
    [Theory]
    [InlineData((int)RunEnd.Done, RunStatus.Complete, ExitCode.Ok)]
    [InlineData((int)RunEnd.Stopped, RunStatus.Complete, ExitCode.Ok)]
    [InlineData((int)RunEnd.Done, RunStatus.Incomplete, ExitCode.Partial)]
    [InlineData((int)RunEnd.Stopped, RunStatus.Incomplete, ExitCode.Partial)]
    [InlineData((int)RunEnd.Done, RunStatus.Failed, ExitCode.Failed)]
    [InlineData((int)RunEnd.EndedByApi, null, ExitCode.Partial)]
    [InlineData((int)RunEnd.Tripped, null, ExitCode.BreakerTripped)]
    [InlineData((int)RunEnd.Tripped, RunStatus.Complete, ExitCode.BreakerTripped)]
    public void ExitCode_when_given_how_the_run_ended_gives_the_code_of_the_table(int ending, RunStatus? status, ExitCode expected)
    {
        Assert.Equal(expected, new RunReport(Guid.Empty, (RunEnd)ending, status, new WorkTally(), new WorkTally()).ExitCode);
    }



    [Fact]
    public void Text_when_the_run_was_not_finished_here_names_how_its_work_ended_and_each_count()
    {
        var report = new RunReport
        (
            Guid.Empty,
            RunEnd.Tripped,
            Status: null,
            new WorkTally { Reported = 12, Failed = 10 },
            new WorkTally { Reported = 3, Failed = 1 }
        );

        Assert.Equal
        (
            $"run {Guid.Empty}: Tripped{Environment.NewLine}room lookups: 12 reported, 10 failed{Environment.NewLine}flight sets: 3 reported, 1 failed",
            report.Text()
        );
    }



    [Fact]
    public void OpenSite_when_no_adapter_is_wired_in_gives_none()
    {
        Assert.Null(Program.OpenSite());
    }



    [Fact]
    public void WorkerOn_when_given_a_machine_names_the_tool_and_the_machine()
    {
        Assert.Equal("bf-scraper on HOME-PC", Program.WorkerOn("HOME-PC"));
    }
}
