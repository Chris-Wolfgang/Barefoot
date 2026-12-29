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
    public void WorkNotFound_when_read_is_a_404_that_names_the_lookup_and_the_run()
    {
        Assert.Equal("run.work_not_found", RunErrors.WorkNotFound.Name);
        Assert.Equal(404, RunErrors.WorkNotFound.Status);
        Assert.Equal("There is no lookup 7 in the run 9.", RunErrors.WorkNotFound.Format(7, 9));
    }



    [Fact]
    public void ResultInvalid_when_read_is_a_422()
    {
        Assert.Equal("run.result_invalid", RunErrors.ResultInvalid.Name);
        Assert.Equal(422, RunErrors.ResultInvalid.Status);
        Assert.Equal
        (
            "A result says exactly one of: what was found, an error, or that the site does not offer it.",
            RunErrors.ResultInvalid.Format()
        );
    }



    [Fact]
    public void ResultConflict_when_read_is_a_422()
    {
        Assert.Equal("run.result_conflict", RunErrors.ResultConflict.Name);
        Assert.Equal(422, RunErrors.ResultConflict.Status);
        Assert.Equal("A different result is already stored for this attempt.", RunErrors.ResultConflict.Format());
    }



    [Fact]
    public void AttemptSuperseded_when_read_is_the_409_of_ADR_0003()
    {
        Assert.Equal("run.attempt_superseded", RunErrors.AttemptSuperseded.Name);
        Assert.Equal(409, RunErrors.AttemptSuperseded.Status);
        Assert.Equal
        (
            "The attempt is no longer the current one. The result was not stored.",
            RunErrors.AttemptSuperseded.Format()
        );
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



    [Fact]
    public void SearchNotFound_when_formatted_names_the_search_and_the_run()
    {
        Assert.Equal("run.search_not_found", RunErrors.SearchNotFound.Name);
        Assert.Equal(404, RunErrors.SearchNotFound.Status);
        Assert.Equal("There is no search 7 in the run 9.", RunErrors.SearchNotFound.Format(7, 9));
    }



    [Fact]
    public void SearchNotSettled_when_formatted_is_a_conflict_that_names_the_search_and_how_many_wait()
    {
        Assert.Equal("run.search_not_settled", RunErrors.SearchNotSettled.Name);
        Assert.Equal(409, RunErrors.SearchNotSettled.Status);
        Assert.Equal
        (
            "The search 7 still has 3 lookups waiting. Its digest is made once each has a result or an error.",
            RunErrors.SearchNotSettled.Format(7, 3)
        );
    }
}
