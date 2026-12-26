using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Wolfgang.Barefoot.Web.Tests.Unit;

/// <summary>
/// <see cref="WebHost"/>, run in memory: an address no page has gets the Not found page inside the shell,
/// and the answer keeps its 404 status (#926).
/// </summary>
public sealed class NotFoundPageTests
{
    [Theory]
    [InlineData("/no-such-page")]
    [InlineData("/searches/abc")]
    [InlineData("/a/b/c")]
    public async Task Get_when_no_page_has_the_address_shows_the_not_found_page_with_404(string path)
    {
        await using var host = new WebApplicationFactory<Program>();
        using var client = host.CreateClient();

        using var answer = await client.GetAsync(new Uri(path, UriKind.Relative));
        var html = await answer.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode);
        Assert.Contains("<title>Not found | Barefoot Vacation</title>", html, StringComparison.Ordinal);
        Assert.Contains("for Sandals &amp; Beaches resorts", html, StringComparison.Ordinal);
        Assert.Contains("Go to the start page", html, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Get_when_the_not_found_page_is_asked_for_by_its_own_address_answers_ok()
    {
        await using var host = new WebApplicationFactory<Program>();
        using var client = host.CreateClient();

        using var answer = await client.GetAsync(new Uri(WebHost.NotFoundPath, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
    }
}
