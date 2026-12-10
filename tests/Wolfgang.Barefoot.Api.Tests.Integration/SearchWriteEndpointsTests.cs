using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

/// <summary>
/// <c>POST /searches</c> and <c>PUT /searches/{id}</c> through the real host: the answers that come
/// before the database is asked anything, each a problem detail.
/// </summary>
public sealed class SearchWriteEndpointsTests
{
    private const string Collection = "/api/v0/searches";

    private const string ValidBody =
        """{"name":"Winter","brand":"Sandals","nightCount":7,"adultCount":2,"windowKind":"OneTime","firstCheckIn":"2027-01-10","lastCheckIn":"2027-01-20"}""";



    [Fact]
    public async Task Post_when_nobody_is_signed_in_answers_401_not_signed_in()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        using var response = await client.PostAsync(new Uri(Collection, UriKind.Relative), Json(ValidBody));

        await AssertProblemAsync(response, HttpStatusCode.Unauthorized, GeneralErrors.NotSignedIn);
    }



    [Fact]
    public async Task Post_when_the_body_is_not_a_definition_answers_400_malformed()
    {
        await using var factory = SignedIn();
        using var client = factory.CreateClient();

        using var response = await client.PostAsync(new Uri(Collection, UriKind.Relative), Json("""{"name":"Winter","nightCount":"7"}"""));

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, GeneralErrors.Malformed);
    }



    [Fact]
    public async Task Put_when_If_Match_is_missing_answers_428_precondition_required()
    {
        await using var factory = SignedIn();
        using var client = factory.CreateClient();

        using var response = await client.PutAsync(new Uri($"{Collection}/{Guid.NewGuid()}", UriKind.Relative), Json(ValidBody));

        await AssertProblemAsync(response, HttpStatusCode.PreconditionRequired, PreconditionErrors.Required);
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
