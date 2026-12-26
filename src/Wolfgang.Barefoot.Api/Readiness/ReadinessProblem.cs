using System.Globalization;
using System.Reflection;
using Microsoft.AspNetCore.Http.Metadata;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Data.Readiness;

namespace Wolfgang.Barefoot.Api.Readiness;

/// <summary>
/// The <c>503</c> an endpoint answers while the database is not ready: the problem detail of
/// <see cref="ReadinessReport.RefusalOf"/> and, when the state says when to come back, a
/// <c>Retry-After</c> header (API-CONVENTIONS, Readiness).
/// </summary>
internal sealed class ReadinessProblem : IResult, IEndpointMetadataProvider
{
    private readonly ErrorCodeException _refusal;

    private readonly DateTimeOffset? _retryAt;



    private ReadinessProblem(ErrorCodeException refusal, DateTimeOffset? retryAt)
    {
        _refusal = refusal;
        _retryAt = retryAt;
    }



    /// <summary>The error code the answer carries.</summary>
    public ErrorCode Code => _refusal.Code;



    /// <summary>
    /// The answer for <paramref name="readiness"/> as it stands, or <see langword="null"/> when it is
    /// <see cref="ReadinessState.Ready"/>. Only <see cref="ReadinessState.QuotaExhausted"/> knows when to
    /// come back: the instant the allowance resets.
    /// </summary>
    public static ReadinessProblem? Of(DatabaseReadiness readiness)
    {
        ArgumentNullException.ThrowIfNull(readiness);

        return In(readiness.Snapshot());
    }



    /// <summary>
    /// The answer for <paramref name="snapshot"/>, built from that one reading only, or
    /// <see langword="null"/> when it is <see cref="ReadinessState.Ready"/>.
    /// </summary>
    public static ReadinessProblem? In(ReadinessSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var retryAt = snapshot.State == ReadinessState.QuotaExhausted ? snapshot.ResetsAtUtc : null;

        return ReadinessReport.RefusalIn(snapshot) is { } refusal
            ? new ReadinessProblem(refusal, retryAt)
            : null;
    }



    /// <summary>Writes the problem detail, after the <c>Retry-After</c> header when there is one.</summary>
    public Task ExecuteAsync(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        if (_retryAt is { } retryAt)
        {
            httpContext.Response.Headers.RetryAfter = retryAt.ToString("R", CultureInfo.InvariantCulture);
        }

        return ProblemWriter.WriteAsync
        (
            httpContext,
            Problems.Of(_refusal, ProblemExceptionHandler.TraceIdOf(httpContext)),
            httpContext.RequestAborted
        );
    }



    /// <summary>Says in the OpenAPI document that the endpoint may answer <c>503</c> with a problem detail.</summary>
    public static void PopulateMetadata(MethodInfo method, EndpointBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Metadata.Add(Produces);
    }



    /// <summary>The <c>503</c> a gated endpoint may answer, as the OpenAPI document lists it.</summary>
    internal static ProducesResponseTypeMetadata Produces { get; } = new
    (
        StatusCodes.Status503ServiceUnavailable,
        typeof(ProblemResponse),
        [ProblemWriter.ContentType]
    );
}
