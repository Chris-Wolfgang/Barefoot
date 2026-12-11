using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.CrossOrigin;

namespace Wolfgang.Barefoot.Api.Tests.Unit.CrossOrigin;

/// <summary>A CORS allow-list entry must be an origin, or the API refuses to start (Barefoot#140).</summary>
public sealed class CrossOriginOptionsValidatorTests
{
    private readonly CrossOriginOptionsValidator _validator = new();



    [Fact]
    public void Validate_when_the_list_is_empty_succeeds()
    {
        Assert.Same(ValidateOptionsResult.Success, _validator.Validate(name: null, new CrossOriginOptions()));
    }



    [Theory]
    [InlineData("https://web.example")]
    [InlineData("https://web.example:8443")]
    [InlineData("HTTPS://Web.Example")]
    public void Validate_when_every_entry_is_an_origin_succeeds(string origin)
    {
        Assert.Same(ValidateOptionsResult.Success, _validator.Validate(name: null, Options(origin)));
    }



    [Theory]
    [InlineData("https://web.example/")]
    [InlineData("https://web.example/app")]
    [InlineData("https://web.example?x=1")]
    [InlineData("https://someone@web.example")]
    [InlineData("ftp://web.example")]
    [InlineData("web.example")]
    [InlineData("*")]
    [InlineData("")]
    public void Validate_when_an_entry_is_not_an_origin_fails_naming_the_key_and_the_entry(string origin)
    {
        var result = _validator.Validate(name: null, Options(origin));

        Assert.True(result.Failed);
        Assert.Equal
        (
            $"Cors:AllowedOrigins holds '{origin}', which is not an origin: an http or https scheme, a host and an optional port, with nothing after them.",
            Assert.Single(result.Failures!)
        );
    }



    [Fact]
    public void Validate_when_two_entries_are_not_origins_names_each()
    {
        var result = _validator.Validate(name: null, Options("https://web.example", "web.example", "https://web.example/"));

        Assert.Equal(2, result.Failures!.Count());
    }



    [Fact]
    public void Validate_when_given_no_options_throws()
    {
        Assert.Throws<ArgumentNullException>("options", () => _validator.Validate(name: null, null!));
    }



    private static CrossOriginOptions Options(params string[] origins)
    {
        return new CrossOriginOptions { AllowedOrigins = origins };
    }
}
