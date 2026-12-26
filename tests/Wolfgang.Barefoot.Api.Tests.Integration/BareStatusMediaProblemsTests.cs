using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

/// <summary>
/// A body of a content type the endpoint does not take is answered <c>415</c> with a problem detail,
/// not with an empty body (Barefoot#884).
/// </summary>
public sealed class BareStatusMediaProblemsTests
{
    [Fact]
    public async Task Post_when_the_body_is_plain_text_answers_415_unsupported_media_type()
    {
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseSetting(SignIn.ModeKey, nameof(SignInMode.Local)));
        using var client = factory.CreateClient();

        using var response = await client.PostAsync
        (
            new Uri("/api/v0/searches/preview", UriKind.Relative),
            new StringContent("""{"name":"Winter"}""", Encoding.UTF8, "text/plain")
        );
        var problem = await response.Content.ReadFromJsonAsync(ContractsJson.Default.ProblemResponse);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Equal(ProblemWriter.ContentType, response.Content.Headers.ContentType?.MediaType);
        Assert.NotNull(problem);
        Assert.NotEmpty(problem.TraceId);
        Assert.Equal
        (
            Problems.Of(GeneralErrors.UnsupportedMediaType, problem.TraceId),
            problem
        );
    }
}
