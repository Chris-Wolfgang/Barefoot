using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

/// <summary>
/// A request body that is null where its record does not allow it, or that leaves out a constructor
/// parameter, is unreadable to the real host: it is answered <c>400 request.malformed</c> and never
/// reaches code that trusts the record (Barefoot#882).
/// </summary>
public sealed class RequestNullabilityTests
{
    private const string Collection = "/api/v0/searches";

    private const string Preview = "/api/v0/searches/preview";



    [Fact]
    public async Task Post_when_the_resort_ids_are_null_answers_400_malformed()
    {
        await using var factory = SignedIn();
        using var client = factory.CreateClient();

        using var response = await client.PostAsync
        (
            new Uri(Collection, UriKind.Relative),
            Json("""{"name":"Winter","brand":"Sandals","resortIds":null,"nightCount":7,"adultCount":2,"windowKind":"OneTime","firstCheckIn":"2027-01-10","lastCheckIn":"2027-01-20"}""")
        );

        await AssertMalformedAsync(response);
    }



    [Fact]
    public async Task Post_when_the_name_is_null_answers_400_malformed()
    {
        await using var factory = SignedIn();
        using var client = factory.CreateClient();

        using var response = await client.PostAsync
        (
            new Uri(Collection, UriKind.Relative),
            Json("""{"name":null,"brand":"Sandals","nightCount":7,"adultCount":2,"windowKind":"OneTime","firstCheckIn":"2027-01-10","lastCheckIn":"2027-01-20"}""")
        );

        await AssertMalformedAsync(response);
    }



    [Fact]
    public async Task Preview_when_the_resort_ids_are_null_answers_400_malformed()
    {
        await using var factory = SignedIn();
        using var client = factory.CreateClient();

        using var response = await client.PostAsync
        (
            new Uri(Preview, UriKind.Relative),
            Json("""{"name":"Winter","brand":"Sandals","resortIds":null,"nightCount":7,"adultCount":2,"windowKind":"NotSet"}""")
        );

        await AssertMalformedAsync(response);
    }



    [Fact]
    public async Task HostJsonOptions_when_a_constructor_parameter_is_missing_refuse_the_body()
    {
        await using var factory = new WebApplicationFactory<Program>();

        var options = factory
            .Services
            .GetRequiredService<IOptions<JsonOptions>>()
            .Value
            .SerializerOptions;

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ClaimRequest>("{}", options));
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



    private static async Task AssertMalformedAsync(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync(ContractsJson.Default.ProblemResponse);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ProblemWriter.ContentType, response.Content.Headers.ContentType?.MediaType);
        Assert.NotNull(problem);
        Assert.Equal
        (
            Problems.Of(GeneralErrors.Malformed, problem.TraceId),
            problem
        );
    }
}
