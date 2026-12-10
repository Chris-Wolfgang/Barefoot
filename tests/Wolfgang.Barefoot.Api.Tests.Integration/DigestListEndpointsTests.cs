using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

public sealed class DigestListEndpointsTests
{
    [Theory]
    [InlineData("/api/v0/digests/mine")]
    [InlineData("/api/v0/digests?undeliveredOnly=true")]
    public async Task Get_when_the_caller_sends_no_token_answers_401_not_signed_in(string route)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri(route, UriKind.Relative));
        var problem = await response.Content.ReadFromJsonAsync(ContractsJson.Default.ProblemResponse);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.NotNull(problem);
        Assert.Equal
        (
            Problems.Of(GeneralErrors.NotSignedIn, problem.TraceId),
            problem
        );
    }
}
