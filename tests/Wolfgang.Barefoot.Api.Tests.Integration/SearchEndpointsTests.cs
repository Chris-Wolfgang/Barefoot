using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

public sealed class SearchEndpointsTests
{
    [Theory]
    [InlineData("/api/v0/searches")]
    [InlineData("/api/v0/searches/40000000-0000-4000-8000-000000000001")]
    public async Task Get_when_the_caller_sends_no_token_answers_the_problem_of_401(string route)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri(route, UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("\"code\":\"auth.not_signed_in\"", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }
}
