namespace Wolfgang.Barefoot.Scraper.Tests.Unit;

/// <summary>
/// <see cref="ScraperConfiguration"/>: the keys of the <c>Api</c> section <c>bf-scraper</c> does not read, and the
/// API's address it does.
/// </summary>
public sealed class ScraperConfigurationTests
{
    [Fact]
    public void UnknownKeys_when_the_section_holds_known_and_unknown_keys_reports_the_unknown_by_full_path_in_key_order()
    {
        var configuration = ScraperRun.Configuration
        (
            ("Api:Token", "secret"),
            ("Api:BaseUrl", "https://api.example.com/"),
            ("Api:BaseUri", "typo")
        );

        Assert.Equal(["Api:BaseUri", "Api:Token"], ScraperConfiguration.UnknownKeys(configuration));
    }



    [Fact]
    public void UnknownKeys_when_a_known_key_is_in_another_case_does_not_report_it()
    {
        Assert.Empty(ScraperConfiguration.UnknownKeys(ScraperRun.Configuration(("API:BASEURL", "https://api.example.com/"))));
    }



    [Fact]
    public void UnknownKeys_when_a_key_is_outside_the_section_does_not_report_it()
    {
        Assert.Empty(ScraperConfiguration.UnknownKeys(ScraperRun.Configuration(("Logging:LogLevel:Default", "Information"))));
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void TryReadBaseUrl_when_the_key_is_not_set_succeeds_with_no_address(string? value)
    {
        Assert.True(ScraperConfiguration.TryReadBaseUrl(ScraperRun.Configuration(("Api:BaseUrl", value)), out var baseUrl));
        Assert.Null(baseUrl);
    }



    [Theory]
    [InlineData("https://api.example.com/", "https://api.example.com/")]
    [InlineData("https://api.example.com", "https://api.example.com/")]
    public void TryReadBaseUrl_when_the_address_is_valid_gives_it_ending_in_a_slash(string value, string expected)
    {
        Assert.True(ScraperConfiguration.TryReadBaseUrl(ScraperRun.Configuration(("Api:BaseUrl", value)), out var baseUrl));
        Assert.Equal(new Uri(expected), baseUrl);
    }



    [Fact]
    public void TryReadBaseUrl_when_the_address_is_plain_http_with_a_port_and_path_gives_it_ending_in_a_slash()
    {
        var address = new UriBuilder(Uri.UriSchemeHttp, "api.example.com", 5080, "barefoot").Uri;

        Assert.True(ScraperConfiguration.TryReadBaseUrl(ScraperRun.Configuration(("Api:BaseUrl", address.AbsoluteUri)), out var baseUrl));
        Assert.Equal(new UriBuilder(Uri.UriSchemeHttp, "api.example.com", 5080, "barefoot/").Uri, baseUrl);
    }



    [Theory]
    [InlineData("api.example.com")]
    [InlineData("/api/")]
    [InlineData("ftp://api.example.com/")]
    [InlineData("file:///c:/api/")]
    [InlineData("https://api.example.com/?region=eu")]
    [InlineData("https://api.example.com/#top")]
    public void TryReadBaseUrl_when_the_address_is_not_valid_fails_with_no_address(string value)
    {
        Assert.False(ScraperConfiguration.TryReadBaseUrl(ScraperRun.Configuration(("Api:BaseUrl", value)), out var baseUrl));
        Assert.Null(baseUrl);
    }
}
