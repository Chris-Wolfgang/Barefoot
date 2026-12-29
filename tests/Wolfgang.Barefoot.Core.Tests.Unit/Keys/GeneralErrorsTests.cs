using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Keys;

public sealed class GeneralErrorsTests
{
    [Fact]
    public void Internal_when_formatted_gives_the_trace_id_and_nothing_else_about_the_failure()
    {
        Assert.Equal("internal.error", GeneralErrors.Internal.Name);
        Assert.Equal(500, GeneralErrors.Internal.Status);
        Assert.Equal(ErrorSeverity.Error, GeneralErrors.Internal.Severity);
        Assert.Equal
        (
            "Something went wrong on our side. Quote the trace id abc123 when you report it.",
            GeneralErrors.Internal.Format("abc123")
        );
    }



    [Fact]
    public void NotSignedIn_when_read_is_a_401_the_caller_can_correct()
    {
        Assert.Equal("auth.not_signed_in", GeneralErrors.NotSignedIn.Name);
        Assert.Equal(401, GeneralErrors.NotSignedIn.Status);
        Assert.Equal(ErrorSeverity.Warning, GeneralErrors.NotSignedIn.Severity);
        Assert.Equal("Sign in to continue.", GeneralErrors.NotSignedIn.Format());
    }



    [Fact]
    public void Forbidden_when_read_is_a_403_that_says_nothing_about_the_data()
    {
        Assert.Equal("auth.forbidden", GeneralErrors.Forbidden.Name);
        Assert.Equal(403, GeneralErrors.Forbidden.Status);
        Assert.Equal(ErrorSeverity.Warning, GeneralErrors.Forbidden.Severity);
        Assert.Equal("You are not allowed to do that.", GeneralErrors.Forbidden.Format());
    }



    [Theory]
    [InlineData("request.malformed", 400, "The request could not be read. Check what was sent.")]
    [InlineData("request.no_such_route", 404, "There is nothing at this address.")]
    [InlineData("request.method_not_allowed", 405, "This address does not take that method.")]
    public void Named_when_given_a_code_of_a_request_no_route_can_take_finds_a_warning_with_its_status
    (
        string name,
        int status,
        string message
    )
    {
        var code = ErrorCodes.Named(name);

        Assert.NotNull(code);
        Assert.Contains(code, new[] { GeneralErrors.Malformed, GeneralErrors.NoSuchRoute, GeneralErrors.MethodNotAllowed });
        Assert.Equal(status, code.Status);
        Assert.Equal(ErrorSeverity.Warning, code.Severity);
        Assert.Equal(message, code.Format());
    }
}
