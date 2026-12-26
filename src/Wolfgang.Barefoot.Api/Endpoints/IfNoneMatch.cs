using Microsoft.Net.Http.Headers;
using Wolfgang.Barefoot.Core.Concurrency;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// Decides whether a read can be answered <c>304</c> from its <c>If-None-Match</c> (ADR 0012 §3), so
/// every resource that hands out an ETag answers the same header the same way.
/// </summary>
internal static class IfNoneMatch
{
    /// <summary>
    /// Whether the <c>If-None-Match</c> of <paramref name="request"/> names <paramref name="version"/>,
    /// or is <c>*</c>.
    /// </summary>
    /// <remarks>
    /// The header may list several tags, and the comparison is weak (RFC 9110 §13.1.2): <c>W/"7"</c>
    /// names version 7 as <c>"7"</c> does, since an intermediary that changes the encoding of a body
    /// weakens its tag. No header, or one that does not parse, names nothing.
    /// </remarks>
    /// <param name="request">The read.</param>
    /// <param name="version">The version the row has now.</param>
    public static bool Names(HttpRequest request, long version)
    {
        var current = new EntityTagHeaderValue(EntityTag.Of(version));

        return request
            .GetTypedHeaders()
            .IfNoneMatch
            .Any
            (
                candidate => candidate.Equals(EntityTagHeaderValue.Any)
                    || candidate.Compare(current, useStrongComparison: false)
            );
    }
}
