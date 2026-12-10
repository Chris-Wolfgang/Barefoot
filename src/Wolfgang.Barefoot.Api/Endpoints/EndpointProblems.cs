using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// How an endpoint lists, in the OpenAPI document, the statuses it answers with a problem detail.
/// </summary>
internal static class EndpointProblems
{
    /// <summary>Lists, in the OpenAPI document, each status the operation answers with a problem detail.</summary>
    /// <param name="builder">The endpoint.</param>
    /// <param name="statuses">The statuses it answers with a problem detail.</param>
    public static RouteHandlerBuilder ProducesProblems(this RouteHandlerBuilder builder, params int[] statuses)
    {
        foreach (var status in statuses)
        {
            builder.Produces<ProblemResponse>(status, ProblemWriter.ContentType);
        }

        return builder;
    }
}
