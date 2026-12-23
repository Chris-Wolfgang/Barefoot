using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// A failure nobody foresaw is logged with its exception and trace id; one the API answers on
/// purpose is not (Barefoot#880).
/// </summary>
public sealed class ProblemExceptionHandlerLoggingTests
{
    [Fact]
    public async Task TryHandleAsync_when_nobody_foresaw_the_failure_logs_the_exception_with_the_trace_id()
    {
        var log = new RecordingLogger();
        var httpContext = CallNamed("call-1");
        var failure = new InvalidOperationException("down");

        await new ProblemExceptionHandler(log).TryHandleAsync(httpContext, failure, CancellationToken.None);

        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Same(failure, entry.Exception);
        Assert.Contains(ProblemExceptionHandler.TraceIdOf(httpContext), entry.Message, StringComparison.Ordinal);
    }



    [Fact]
    public async Task TryHandleAsync_when_a_service_refused_logs_nothing()
    {
        var log = new RecordingLogger();

        await new ProblemExceptionHandler(log).TryHandleAsync
        (
            CallNamed("call-1"),
            new ErrorCodeException(PreconditionErrors.Failed),
            CancellationToken.None
        );

        Assert.Empty(log.Entries);
    }



    [Fact]
    public async Task TryHandleAsync_when_the_host_could_not_read_the_request_logs_nothing()
    {
        var log = new RecordingLogger();

        await new ProblemExceptionHandler(log).TryHandleAsync
        (
            CallNamed("call-1"),
            new BadHttpRequestException("Failed to read parameter."),
            CancellationToken.None
        );

        Assert.Empty(log.Entries);
    }



    [Fact]
    public async Task TryHandleAsync_when_the_caller_gave_up_logs_nothing()
    {
        var log = new RecordingLogger();
        using var aborted = new CancellationTokenSource();
        await aborted.CancelAsync();
        var httpContext = CallNamed("call-1");
        httpContext.RequestAborted = aborted.Token;

        await new ProblemExceptionHandler(log).TryHandleAsync
        (
            httpContext,
            new OperationCanceledException(aborted.Token),
            CancellationToken.None
        );

        Assert.Empty(log.Entries);
    }



    [Fact]
    public async Task TryHandleAsync_when_a_cancellation_was_not_the_callers_logs_it()
    {
        var log = new RecordingLogger();
        var failure = new TaskCanceledException("a timeout of the server's own");

        await new ProblemExceptionHandler(log).TryHandleAsync(CallNamed("call-1"), failure, CancellationToken.None);

        Assert.Same(failure, Assert.Single(log.Entries).Exception);
    }



    [Fact]
    public async Task TryHandleAsync_when_made_for_the_host_logs_through_the_typed_logger()
    {
        using var provider = new RecordingLoggerProvider();
        using var factory = LoggerFactory.Create(logging => logging.AddProvider(provider));
        var failure = new InvalidOperationException("down");

        await new ProblemExceptionHandler(factory.CreateLogger<ProblemExceptionHandler>()).TryHandleAsync
        (
            CallNamed("call-1"),
            failure,
            CancellationToken.None
        );

        Assert.Same(failure, Assert.Single(provider.Logger.Entries).Exception);
    }



    [Fact]
    public async Task TryHandleAsync_when_made_with_no_logger_still_answers_the_failure()
    {
        var httpContext = CallNamed("call-1");

        var handled = await new ProblemExceptionHandler().TryHandleAsync
        (
            httpContext,
            new InvalidOperationException("down"),
            CancellationToken.None
        );

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, httpContext.Response.StatusCode);
    }



    /// <summary>A call with a response body to write to and the server's own id.</summary>
    private static DefaultHttpContext CallNamed(string traceIdentifier)
    {
        var httpContext = new DefaultHttpContext { TraceIdentifier = traceIdentifier };
        httpContext.Response.Body = new MemoryStream();

        return httpContext;
    }
}
