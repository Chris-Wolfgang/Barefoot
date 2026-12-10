using Wolfgang.Barefoot.Data.Readiness;

namespace Wolfgang.Barefoot.Api.Readiness;

/// <summary>
/// The gate of the data endpoints (ADR 0001 §2): until the database is ready, an endpoint behind it
/// answers the <c>503</c> of the state (<see cref="ReadinessProblem"/>) and its handler does not run.
/// Every call is a request in ADR 0001's sense: it starts a probe when the state calls for one.
/// </summary>
internal sealed class ReadinessGate : IEndpointFilter
{
    private readonly DatabaseReadiness _readiness;



    /// <summary>Makes the gate of the host's <paramref name="readiness"/>.</summary>
    public ReadinessGate(DatabaseReadiness readiness)
    {
        ArgumentNullException.ThrowIfNull(readiness);

        _readiness = readiness;
    }



    /// <summary>
    /// The group every data endpoint maps on: under <paramref name="routes"/>' prefix, behind the gate,
    /// and listing the <c>503</c> in the OpenAPI document.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static RouteGroupBuilder MapGated(IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("");

        group
            .AddEndpointFilter<ReadinessGate>()
            .WithMetadata(ReadinessProblem.Produces);

        return group;
    }



    /// <summary>Answers the <c>503</c> of the state, or calls the endpoint when the database is ready.</summary>
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(next);

        _readiness.Check();

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        return ReadinessProblem.Of(_readiness) ?? await next(context).ConfigureAwait(false);
    }
}
