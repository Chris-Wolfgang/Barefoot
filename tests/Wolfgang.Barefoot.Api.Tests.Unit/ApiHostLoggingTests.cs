using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// Every API log entry carries the trace id its problem detail reports (Barefoot#142).
/// </summary>
public sealed class ApiHostLoggingTests
{
    [Fact]
    public void LogTraceIds_when_logging_tracks_nothing_keeps_the_trace_id_in_every_entrys_scopes()
    {
        using var services = new ServiceCollection()
            .AddLogging(ApiHost.LogTraceIds)
            .BuildServiceProvider();

        var tracking = services.GetRequiredService<IOptions<LoggerFactoryOptions>>().Value.ActivityTrackingOptions;

        Assert.Equal(ActivityTrackingOptions.TraceId, tracking);
    }



    [Fact]
    public void LogTraceIds_when_called_has_the_console_write_the_scopes()
    {
        using var services = new ServiceCollection()
            .AddLogging(ApiHost.LogTraceIds)
            .BuildServiceProvider();

        Assert.True(services.GetRequiredService<IOptionsMonitor<SimpleConsoleFormatterOptions>>().CurrentValue.IncludeScopes);
    }



    [Fact]
    public async Task Create_when_the_api_is_built_writes_the_trace_id_with_every_console_entry()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var tracking = app.Services.GetRequiredService<IOptions<LoggerFactoryOptions>>().Value.ActivityTrackingOptions;

        Assert.True(tracking.HasFlag(ActivityTrackingOptions.TraceId));
        Assert.True(app.Services.GetRequiredService<IOptionsMonitor<SimpleConsoleFormatterOptions>>().CurrentValue.IncludeScopes);
    }
}
