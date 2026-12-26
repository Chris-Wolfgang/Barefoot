using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Keys;

public sealed class GeneralErrorsMediaTests
{
    [Theory]
    [InlineData("request.not_acceptable", 406, "This address cannot answer in a format the request accepts.")]
    [InlineData("request.too_large", 413, "The request is too large.")]
    [InlineData("request.unsupported_media_type", 415, "This address does not take a body of that content type.")]
    public void Named_when_given_a_code_of_a_body_or_answer_the_host_cannot_take_finds_a_warning_with_its_status
    (
        string name,
        int status,
        string message
    )
    {
        var code = ErrorCodes.Named(name);

        Assert.NotNull(code);
        Assert.Contains(code, new[] { GeneralErrors.NotAcceptable, GeneralErrors.TooLarge, GeneralErrors.UnsupportedMediaType });
        Assert.Equal(status, code.Status);
        Assert.Equal(ErrorSeverity.Warning, code.Severity);
        Assert.Equal(message, code.Format());
    }
}
