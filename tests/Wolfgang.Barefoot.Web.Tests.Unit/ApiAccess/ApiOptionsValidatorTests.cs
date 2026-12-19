using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Web.ApiAccess;

namespace Wolfgang.Barefoot.Web.Tests.Unit.ApiAccess;

/// <summary>
/// <see cref="ApiOptionsValidator"/>: the API address is refused at start-up, by key, unless it is an absolute http or https address.
/// </summary>
public sealed class ApiOptionsValidatorTests
{
    private readonly ApiOptionsValidator _validator = new();



    public static TheoryData<Uri> Accepted => new()
    {
        new Uri("https://api.example.com/"),
        new Uri("https://api.example.com/barefoot"),
        new UriBuilder(Uri.UriSchemeHttp, "api.example.com", 8080).Uri,
    };



    [Theory]
    [MemberData(nameof(Accepted))]
    public void Validate_when_the_address_is_absolute_http_or_https_succeeds(Uri address)
    {
        var result = _validator.Validate(Options.DefaultName, new ApiOptions { BaseUrl = address });

        Assert.True(result.Succeeded);
    }



    [Fact]
    public void Validate_when_the_address_is_not_set_fails_naming_the_key()
    {
        var result = _validator.Validate(Options.DefaultName, new ApiOptions());

        Assert.True(result.Failed);
        Assert.Equal
        (
            "Api:BaseUrl is not set. Set it to the API's address, such as https://api.example.com/.",
            result.FailureMessage
        );
    }



    [Theory]
    [InlineData("/api/")]
    [InlineData("ftp://api.example.com/")]
    [InlineData("https://api.example.com/?a=1")]
    [InlineData("https://api.example.com/#top")]
    public void Validate_when_the_address_is_not_an_absolute_http_address_fails_naming_the_key_and_value(string address)
    {
        var result = _validator.Validate(Options.DefaultName, new ApiOptions { BaseUrl = new Uri(address, UriKind.RelativeOrAbsolute) });

        Assert.True(result.Failed);
        Assert.Equal
        (
            $"Api:BaseUrl is '{address}', which is not an absolute http or https address with no query and no fragment.",
            result.FailureMessage
        );
    }



    [Fact]
    public void Validate_when_the_options_are_null_throws()
    {
        Assert.Throws<ArgumentNullException>(() => _validator.Validate(Options.DefaultName, null!));
    }
}
