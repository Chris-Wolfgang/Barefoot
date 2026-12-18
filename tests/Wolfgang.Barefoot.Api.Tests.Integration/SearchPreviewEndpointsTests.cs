using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

/// <summary>
/// <c>POST /searches/preview</c> through the real host (Barefoot#69): the answers that come before
/// the database is asked anything, each a problem detail.
/// </summary>
public sealed class SearchPreviewEndpointsTests
{
    private const string Route = "/api/v0/searches/preview";



    [Fact]
    public async Task Post_when_nobody_is_signed_in_answers_401_not_signed_in()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        using var response = await client.PostAsync(new Uri(Route, UriKind.Relative), Json("""{"name":"Winter","brand":"Sandals","nightCount":7,"adultCount":2,"windowKind":"NotSet"}"""));

        await AssertProblemAsync(response, HttpStatusCode.Unauthorized, GeneralErrors.NotSignedIn);
    }



    [Fact]
    public async Task Post_when_the_body_is_not_a_definition_answers_400_malformed()
    {
        await using var factory = SignedIn();
        using var client = factory.CreateClient();

        using var response = await client.PostAsync(new Uri(Route, UriKind.Relative), Json("""{"name":"Winter","nightCount":"7"}"""));

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, GeneralErrors.Malformed);
    }



    private static WebApplicationFactory<Program> SignedIn()
    {
        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseSetting(SignIn.ModeKey, nameof(SignInMode.Local)));
    }



    private static StringContent Json(string body)
    {
        return new StringContent(body, Encoding.UTF8, "application/json");
    }



    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, ErrorCode code)
    {
        var problem = await response.Content.ReadFromJsonAsync(ContractsJson.Default.ProblemResponse);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(ProblemWriter.ContentType, response.Content.Headers.ContentType?.MediaType);
        Assert.NotNull(problem);
        Assert.Equal
        (
            Problems.Of(code, problem.TraceId),
            problem
        );
    }
}
