using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.Digests;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Digests;

public sealed class WebUiDigestLinksTests
{
    private static readonly Guid RunId = Guid.Parse("74000000-0000-4000-8000-000000000001");

    private static readonly Guid SearchId = Guid.Parse("74000000-0000-4000-8000-000000000002");

    private static readonly Guid ResortId = Guid.Parse("74000000-0000-4000-8000-000000000003");



    [Theory]
    [InlineData("https://app.example.com")]
    [InlineData("https://app.example.com/")]
    public void ForSearch_when_the_web_ui_address_is_set_lands_on_the_search_results_with_the_run_chosen(string address)
    {
        var links = LinksAt(new Uri(address));

        Assert.Equal
        (
            new Uri("https://app.example.com/searches/74000000-0000-4000-8000-000000000002/results?run=74000000-0000-4000-8000-000000000001"),
            links.ForSearch(RunId, SearchId)
        );
    }



    [Fact]
    public void ForResort_when_the_web_ui_address_has_a_path_keeps_it_and_chooses_the_resort_too()
    {
        var links = LinksAt(new Uri("https://example.com/barefoot/"));

        Assert.Equal
        (
            new Uri("https://example.com/barefoot/searches/74000000-0000-4000-8000-000000000002/results?run=74000000-0000-4000-8000-000000000001&resort=74000000-0000-4000-8000-000000000003"),
            links.ForResort(RunId, SearchId, ResortId)
        );
    }



    [Fact]
    public void ForSearch_when_the_web_ui_address_is_not_set_names_its_key_and_so_does_ForResort()
    {
        var links = LinksAt(address: null);

        var search = Assert.Throws<InvalidOperationException>(() => links.ForSearch(RunId, SearchId));
        var resort = Assert.Throws<InvalidOperationException>(() => links.ForResort(RunId, SearchId, ResortId));

        Assert.Equal("Barefoot:WebUiBaseUrl is not set, so a digest cannot link to the web UI.", search.Message);
        Assert.Equal(search.Message, resort.Message);
    }



    [Fact]
    public void Constructor_when_given_no_options_throws()
    {
        Assert.Throws<ArgumentNullException>("options", () => new WebUiDigestLinks(null!));
    }



    private static WebUiDigestLinks LinksAt(Uri? address)
    {
        return new WebUiDigestLinks(Options.Create(new DigestOptions { WebUiBaseUrl = address }));
    }
}
