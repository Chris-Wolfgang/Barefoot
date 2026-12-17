using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Api.Readiness;
using Wolfgang.Barefoot.Data.Readiness;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Readiness;

/// <summary>
/// The host's readiness logs its own changes of state through the host's logging, with no caller
/// having to watch it (ADR 0001 §2).
/// </summary>
public sealed class ApiReadinessWatchedTests
{
    [Fact]
    public async Task AddReadiness_when_the_database_cannot_be_reached_logs_the_change_through_the_host()
    {
        await using var app = ApiHost.Create
        (
            [
                "--environment=Production",
                "--ConnectionStrings:Barefoot=Server=tcp:barefoot.invalid,1433",
                "--Database:ConnectTimeoutSeconds=1",
                "--Database:MaxRetryCount=0",
            ]
        );
        var log = new RecordingLogger();
        app.Services.GetRequiredService<ILoggerFactory>().AddProvider(new Recording(log));
        var readiness = app.Services.GetRequiredService<DatabaseReadiness>();

        await readiness.WaitUntilReadyAsync(CancellationToken.None);

        Assert.Contains
        (
            log.Entries,
            entry => entry.Level == LogLevel.Warning && entry.Message.StartsWith("Database readiness is Unavailable after 1 attempt(s)", StringComparison.Ordinal)
        );
    }



    /// <summary>Hands every category the one <see cref="RecordingLogger"/>.</summary>
    private sealed class Recording(RecordingLogger log) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName)
        {
            return log;
        }



        public void Dispose()
        {
        }
    }
}
