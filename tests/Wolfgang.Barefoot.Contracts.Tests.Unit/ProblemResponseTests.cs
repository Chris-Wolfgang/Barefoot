namespace Wolfgang.Barefoot.Contracts.Tests.Unit;

public sealed class ProblemResponseTests
{
    [Fact]
    public void Constructor_when_given_values_keeps_them()
    {
        var problem = new ProblemResponse("errors#run-not_found", 404, "There is no run 7.", "run.not_found", "error", "abc123");

        Assert.Equal("errors#run-not_found", problem.Type);
        Assert.Equal(404, problem.Status);
        Assert.Equal("There is no run 7.", problem.Detail);
        Assert.Equal("run.not_found", problem.Code);
        Assert.Equal("error", problem.Severity);
        Assert.Equal("abc123", problem.TraceId);
    }
}
