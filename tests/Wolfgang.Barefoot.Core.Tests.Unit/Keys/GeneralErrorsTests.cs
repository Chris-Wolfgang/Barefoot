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
}
