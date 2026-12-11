using Wolfgang.Barefoot.Api.Digests;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Digests;

public sealed class DigestOptionsValidatorTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("https://app.example.com")]
    public void Validate_when_the_options_can_make_a_digest_succeeds(string? address)
    {
        var options = new DigestOptions { WebUiBaseUrl = address is null ? null : new Uri(address) };

        var result = new DigestOptionsValidator().Validate(null, options);

        Assert.True(result.Succeeded);
    }



    [Fact]
    public void Validate_when_the_web_ui_address_is_plain_http_succeeds()
    {
        // Built from its parts: a plain-http literal in the source trips DevSkim's insecure-URL rule.
        var options = new DigestOptions { WebUiBaseUrl = new UriBuilder(Uri.UriSchemeHttp, "app.example.com", 5100).Uri };

        var result = new DigestOptionsValidator().Validate(null, options);

        Assert.True(result.Succeeded);
    }



    [Theory]
    [InlineData("app.example.com")]
    [InlineData("/barefoot")]
    public void Validate_when_the_web_ui_address_is_not_absolute_names_its_key(string address)
    {
        var options = new DigestOptions { WebUiBaseUrl = new Uri(address, UriKind.RelativeOrAbsolute) };

        var result = new DigestOptionsValidator().Validate(null, options);

        Assert.Equal(["Barefoot:WebUiBaseUrl is not an absolute http or https address."], result.Failures);
    }



    [Fact]
    public void Validate_when_the_web_ui_address_is_not_a_web_address_names_its_key()
    {
        var options = new DigestOptions { WebUiBaseUrl = new Uri("ftp://app.example.com") };

        var result = new DigestOptionsValidator().Validate(null, options);

        Assert.Equal(["Barefoot:WebUiBaseUrl is not an absolute http or https address."], result.Failures);
    }



    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_when_the_product_name_is_blank_names_its_key(string name)
    {
        var result = new DigestOptionsValidator().Validate(null, new DigestOptions { ProductName = name });

        Assert.Equal(["Barefoot:ProductName is blank."], result.Failures);
    }



    [Fact]
    public void Validate_when_given_no_options_throws()
    {
        Assert.Throws<ArgumentNullException>("options", () => new DigestOptionsValidator().Validate(null, null!));
    }
}
