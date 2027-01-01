using System.Net;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Core.SystemStatus;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// The exit code a headless tool ends with when a call to the API failed (docs/MIGRATE.md, Exit
/// codes; ADR 0010 §8; ADR 0001 §2–§4).
/// </summary>
/// <example>
/// <code>
/// catch (Exception failure) when (ApiExitCodes.Of(failure) is { } code)
/// {
///     await error.WriteLineAsync(failure.Message);
///     return code;
/// }
/// </code>
/// </example>
public static class ApiExitCodes
{
    /// <summary>
    /// The exit code for <paramref name="failure"/>, or <see langword="null"/> when it is not a failure
    /// of the API or of reaching it, and the tool decides.
    /// </summary>
    /// <param name="failure">What a client call threw, after the retry budget was spent.</param>
    /// <returns>
    /// <see cref="ExitCode.VersionMismatch"/> for a contract mismatch;
    /// <see cref="ExitCode.ApiUnavailable"/> when the API could not be reached or did not answer in time,
    /// or a gateway answered for it (a <c>502</c>, a <c>504</c>, or a <c>503</c> with no Barefoot problem);
    /// for a readiness <c>503</c>, <see cref="ExitCode.QuotaExhausted"/>,
    /// <see cref="ExitCode.MissingMigration"/>, <see cref="ExitCode.Refused"/> (a newer schema) or
    /// <see cref="ExitCode.DatabaseUnavailable"/>; otherwise <see langword="null"/>.
    /// </returns>
    public static ExitCode? Of(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);

        return failure switch
        {
            ContractMismatchException => ExitCode.VersionMismatch,
            HttpRequestException => ExitCode.ApiUnavailable,

            // HttpClient's own timeout; a caller's cancellation has no TimeoutException inside.
            TaskCanceledException { InnerException: TimeoutException } => ExitCode.ApiUnavailable,
            ApiCallException answer when RetryPolicy.IsGatewayAnswer(answer.Status, answer.Problem) => ExitCode.ApiUnavailable,
            ApiCallException { Status: HttpStatusCode.ServiceUnavailable } answer => OfReadiness(answer.Problem?.Code),
            _ => null,
        };
    }



    private static ExitCode? OfReadiness(string? code)
    {
        if (string.Equals(code, DatabaseErrors.QuotaExhausted.Name, StringComparison.Ordinal))
        {
            return ExitCode.QuotaExhausted;
        }

        if (string.Equals(code, DatabaseErrors.MissingMigration.Name, StringComparison.Ordinal))
        {
            return ExitCode.MissingMigration;
        }

        if (string.Equals(code, DatabaseErrors.NewerSchema.Name, StringComparison.Ordinal))
        {
            return ExitCode.Refused;
        }

        return string.Equals(code, DatabaseErrors.Waking.Name, StringComparison.Ordinal)
            || string.Equals(code, DatabaseErrors.Unavailable.Name, StringComparison.Ordinal)
                ? ExitCode.DatabaseUnavailable
                : null;
    }
}
