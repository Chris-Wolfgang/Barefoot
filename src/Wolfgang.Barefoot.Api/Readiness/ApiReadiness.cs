using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.Data;
using Wolfgang.Barefoot.Data;
using Wolfgang.Barefoot.Data.Readiness;
using Wolfgang.Barefoot.Data.Schema;

namespace Wolfgang.Barefoot.Api.Readiness;

/// <summary>
/// The API's one <see cref="DatabaseReadiness"/>: it probes by reading the schema through a context of
/// its own, tells the free-quota failure by <see cref="DatabaseOptions"/>, and logs every change of
/// state; a failure at Warning with the SQL error numbers, so the first real quota pause shows
/// whether the configured numbers are right (ADR 0001 §2).
/// </summary>
internal static class ApiReadiness
{
    /// <summary>Registers the readiness of the host as a singleton.</summary>
    public static IServiceCollection AddReadiness(this IServiceCollection services)
    {
        return services.AddSingleton(Create);
    }



    /// <summary>The SQL Server error numbers <paramref name="failure"/> carries; none for any other exception.</summary>
    internal static IEnumerable<int> ErrorNumbersOf(Exception failure)
    {
        return failure is SqlException sqlServer
            ? sqlServer
                .Errors
                .Cast<SqlError>()
                .Select(error => error.Number)
            : [];
    }



    /// <summary>
    /// The SQL Server error numbers of <paramref name="failure"/> and every exception inside it: EF wraps a
    /// failure it retried in a <c>RetryLimitExceededException</c>.
    /// </summary>
    internal static IEnumerable<int> ErrorNumbersIn(Exception failure)
    {
        for (var exception = failure; exception is not null; exception = exception.InnerException)
        {
            foreach (var number in ErrorNumbersOf(exception))
            {
                yield return number;
            }
        }
    }



    private static DatabaseReadiness Create(IServiceProvider services)
    {
        var options = services.GetRequiredService<IOptions<DatabaseOptions>>().Value;
        var scopes = services.GetRequiredService<IServiceScopeFactory>();
        var log = services
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(DatabaseReadiness));

        var readiness = new DatabaseReadiness
        (
            cancellationToken => ProbeAsync(scopes, cancellationToken),
            new FreeQuotaClassifier(options.FreeQuotaErrorNumbers, options.FreeQuotaMessagePattern, ErrorNumbersOf),
            services.GetRequiredService<TimeProvider>()
        );

        Watch(readiness, log);

        return readiness;
    }



    /// <summary>Logs every change of <paramref name="readiness"/>'s state to <paramref name="log"/>.</summary>
    internal static void Watch(DatabaseReadiness readiness, ILogger log)
    {
        readiness.Changed += (_, changed) => Log(log, readiness, changed.State);
    }



    private static async Task<SchemaStatus> ProbeAsync(IServiceScopeFactory scopes, CancellationToken cancellationToken)
    {
        var scope = scopes.CreateAsyncScope();

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await using (scope.ConfigureAwait(false))
        {
            var context = scope.ServiceProvider.GetRequiredService<BarefootDbContext>();

            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            return await SchemaProbe
                .ReadAsync(context, cancellationToken)
                .ConfigureAwait(false);
        }
    }



    internal static void Log(ILogger log, DatabaseReadiness readiness, ReadinessState state)
    {
        if (readiness.LastError is { } failure && state is ReadinessState.Unavailable or ReadinessState.QuotaExhausted)
        {
            log.LogWarning
            (
                "Database readiness is {State} after {Attempts} attempt(s) and {Elapsed}; SQL error numbers [{Numbers}]: {Message}",
                state,
                readiness.Attempts,
                readiness.Elapsed,
                string.Join(", ", ErrorNumbersIn(failure)),
                failure.Message
            );

            return;
        }

        log.LogInformation("Database readiness is {State} after {Attempts} attempt(s) and {Elapsed}", state, readiness.Attempts, readiness.Elapsed);
    }
}
