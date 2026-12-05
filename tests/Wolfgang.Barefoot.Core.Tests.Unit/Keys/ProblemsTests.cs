using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Keys;

public sealed class ProblemsTests
{
    [Fact]
    public void Of_when_given_a_refusal_writes_its_code_status_message_and_the_trace_id()
    {
        var problem = Problems.Of(new ErrorCodeException(RunErrors.NotFound, 7), "abc123");

        Assert.Equal("errors#run-not_found", problem.Type);
        Assert.Equal(404, problem.Status);
        Assert.Equal("There is no run 7.", problem.Detail);
        Assert.Equal("run.not_found", problem.Code);
        Assert.Equal("error", problem.Severity);
        Assert.Equal("abc123", problem.TraceId);
    }



    [Fact]
    public void Of_when_given_a_code_formats_its_message_with_the_arguments()
    {
        var problem = Problems.Of(GeneralErrors.Forbidden, "abc123");
        var named = Problems.Of(RunErrors.NotFound, "abc123", 9);

        Assert.Equal(403, problem.Status);
        Assert.Equal("auth.forbidden", problem.Code);
        Assert.Equal("warning", problem.Severity);
        Assert.Equal("You are not allowed to do that.", problem.Detail);
        Assert.Equal("There is no run 9.", named.Detail);
    }



    [Fact]
    public void Unhandled_when_asked_gives_a_500_that_carries_the_trace_id_and_nothing_else()
    {
        var problem = Problems.Unhandled("abc123");

        Assert.Equal(500, problem.Status);
        Assert.Equal("internal.error", problem.Code);
        Assert.Equal("errors#internal-error", problem.Type);
        Assert.Equal("error", problem.Severity);
        Assert.Equal("abc123", problem.TraceId);
        Assert.Equal("Something went wrong on our side. Quote the trace id abc123 when you report it.", problem.Detail);
    }



    [Theory]
    [InlineData(ErrorSeverity.Information, "information")]
    [InlineData(ErrorSeverity.Warning, "warning")]
    [InlineData(ErrorSeverity.Error, "error")]
    public void NameOf_when_given_a_severity_gives_its_name_in_lower_case(ErrorSeverity severity, string name)
    {
        Assert.Equal(name, Problems.NameOf(severity));
    }



    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Of_when_the_trace_id_is_empty_throws(string traceId)
    {
        Assert.Throws<ArgumentException>("traceId", () => Problems.Of(GeneralErrors.Forbidden, traceId));
        Assert.Throws<ArgumentException>("traceId", () => Problems.Of(new ErrorCodeException(GeneralErrors.Forbidden), traceId));
        Assert.Throws<ArgumentException>("traceId", () => Problems.Unhandled(traceId));
    }



    [Fact]
    public void Of_when_an_argument_is_missing_or_the_values_do_not_fit_throws()
    {
        Assert.Throws<ArgumentNullException>("refusal", () => Problems.Of((ErrorCodeException)null!, "abc123"));
        Assert.Throws<ArgumentNullException>("code", () => Problems.Of((ErrorCode)null!, "abc123"));
        Assert.Throws<ArgumentNullException>("traceId", () => Problems.Of(GeneralErrors.Forbidden, null!));
        Assert.Throws<ArgumentException>("arguments", () => Problems.Of(RunErrors.NotFound, "abc123"));
    }
}
