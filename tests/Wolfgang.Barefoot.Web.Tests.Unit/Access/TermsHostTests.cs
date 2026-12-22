using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Web.Access;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Access;

/// <summary>
/// The terms in the whole host (Barefoot#59): in <see cref="WebSignInMode.Entra"/> a prerendered page shows
/// nothing of itself and asks the API nothing; where nobody signs in, every page is open.
/// </summary>
public sealed class TermsHostTests
{
    [Fact]
    public async Task Prerender_when_entra_shows_no_page_and_asks_the_api_nothing()
    {
        await using var session = new EntraSession(_ => ApiAnswers.Recorded());
        await session.SignInAsync("/");

        using var answer = await session.GetAsync("/");
        var html = await answer.Content.ReadAsStringAsync(CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.DoesNotContain("looks up the resorts and flights of your searches", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<dialog", html, StringComparison.Ordinal);

        // Only the record of the sign-in itself.
        Assert.Single(session.Api.Requests);
    }



    [Fact]
    public async Task Services_when_entra_hold_one_answer_for_each_circuit()
    {
        await using var session = new EntraSession(_ => ApiAnswers.Recorded());
        await using var circuit = session.Services.CreateAsyncScope();
        await using var another = session.Services.CreateAsyncScope();

        var terms = circuit.ServiceProvider.GetRequiredService<TermsAcceptance>();

        Assert.Null(terms.IsAccepted);
        Assert.Same(terms, circuit.ServiceProvider.GetRequiredService<TermsAcceptance>());
        Assert.NotSame(terms, another.ServiceProvider.GetRequiredService<TermsAcceptance>());
    }



    [Fact]
    public async Task Prerender_when_nobody_signs_in_shows_the_page()
    {
        await using var host = new WebApplicationFactory<Program>();
        using var browser = host.CreateClient();

        Assert.Contains("looks up the resorts and flights of your searches", await browser.GetStringAsync(new Uri("/", UriKind.Relative), CancellationToken.None), StringComparison.Ordinal);
    }
}
