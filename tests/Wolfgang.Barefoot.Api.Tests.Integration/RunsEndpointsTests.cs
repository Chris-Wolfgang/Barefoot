using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

public sealed class RunsEndpointsTests
{
    [Theory]
    [InlineData("/api/v0/runs")]
    [InlineData("/api/v0/runs/current")]
    public async Task Get_when_the_caller_sends_no_token_answers_401_not_signed_in(string route)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        using var answer = await client.GetAsync(route);

        Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode);
        Assert.Equal("application/problem+json", answer.Content.Headers.ContentType?.MediaType);
        Assert.Contains("\"code\":\"auth.not_signed_in\"", await answer.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }
}
