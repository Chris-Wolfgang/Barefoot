using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

/// <summary>
/// A call that fails in a way nobody foresaw leaves a log entry with the exception and the trace id
/// its problem detail reports (Barefoot#880).
/// </summary>
public sealed class ProblemExceptionHandlerLoggingTests
{
    [Fact]
    public async Task TryHandleAsync_when_nobody_foresaw_the_failure_logs_the_exception_with_the_trace_id_it_answers()
    {
        var failure = new InvalidOperationException("the endpoint broke");
        await using var factory = new WebApplicationFactory<Program>();
        await using var failing = factory.WithWebHostBuilder
        (
            builder => builder
                .ConfigureServices
                (
                    services => services
                        .AddSingleton<ILoggerProvider, RecordingLoggerProvider>()
                        .AddSingleton<IStartupFilter>(new FailureAfterTheRoutes(failure))
                )
        );
        var provider = failing
            .Services
            .GetServices<ILoggerProvider>()
            .OfType<RecordingLoggerProvider>()
            .Single();
        using var client = failing.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/v0/no-such-route", UriKind.Relative));
        var problem = await response.Content.ReadFromJsonAsync(ContractsJson.Default.ProblemResponse);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.NotNull(problem);
        var entry = Assert.Single(provider.Logger.Entries, entry => ReferenceEquals(failure, entry.Exception));
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Contains(problem.TraceId, entry.Message, StringComparison.Ordinal);
    }



    /// <summary>
    /// Adds a last step to the host's own pipeline that throws, so the failure passes through
    /// everything the host put before it.
    /// </summary>
    private sealed class FailureAfterTheRoutes(Exception failure) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        {
            return app =>
            {
                next(app);
                app.Run(_ => throw failure);
            };
        }
    }
}
