using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// Reads back the problem detail a call wrote to a response body held in memory.
/// </summary>
internal static class ProblemBody
{
    /// <summary>
    /// The problem detail in the body of <paramref name="httpContext"/>'s response, read from the start.
    /// </summary>
    /// <param name="httpContext">A call whose response body is a <see cref="MemoryStream"/>.</param>
    public static async Task<ProblemResponse?> ReadAsync(HttpContext httpContext)
    {
        var body = httpContext.Response.Body;
        body.Position = 0;

        return await JsonSerializer.DeserializeAsync(body, ContractsJson.Default.ProblemResponse);
    }
}
