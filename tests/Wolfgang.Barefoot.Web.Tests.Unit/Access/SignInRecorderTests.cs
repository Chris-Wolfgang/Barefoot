using System.Net;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Access;
using Wolfgang.Barefoot.Web.ApiAccess;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Access;

/// <summary>
/// <see cref="SignInRecorder"/>: a sign-in is recorded by the API, waits for a sleeping database only for
/// the grace, never fails, and is recorded later when it could not be at once (Barefoot#58, ADR 0001).
/// </summary>
public sealed class SignInRecorderTests
{
    private const string Scope = "api://barefoot-api/access_as_user";

    private const string Token = "the-token";

    private static readonly ClaimsPrincipal Person = Named("ada");

    private readonly FakeTimeProvider _clock = TestClock.Create();

    private readonly RecordingLogger _log = new();

    private readonly RecordingTokenAcquisition _tokens = new(Token);



    [Fact]
    public async Task RecordAsync_when_the_api_answers_records_the_person_with_their_token()
    {
        using var api = new RecordingHttpHandler(_ => ApiAnswers.Recorded());

        await Recorder(api, CancellationToken.None).RecordAsync(Person, _tokens, Scope);

        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri("https://api.example.com/api/v0/users/me/sign-in"), "Bearer " + Token), Assert.Single(api.Requests));
        Assert.Same(Person, _tokens.User);
        Assert.Equal([Scope], _tokens.Scopes);
        Assert.Equal(new LogEntry(LogLevel.Information, "The API recorded a sign-in.", null), Assert.Single(_log.Entries));
    }



    [Fact]
    public async Task RecordAsync_when_the_database_sleeps_waits_for_the_grace_and_records_once_it_is_awake()
    {
        var awake = new StrongBox<bool>();
        using var api = new RecordingHttpHandler(_ => awake.Value ? ApiAnswers.Recorded() : ApiAnswers.Waking());
        var signIn = Recorder(api, CancellationToken.None).RecordAsync(Person, _tokens, Scope);

        _clock.Advance(SignInRecorder.Grace - TimeSpan.FromTicks(1));
        Assert.False(signIn.IsCompleted);

        _clock.Advance(TimeSpan.FromTicks(1));
        await signIn;
        Assert.Contains(_log.Entries, entry => entry == new LogEntry(LogLevel.Information, "The API has not recorded a sign-in after 00:00:02; the person goes on and the call continues.", null));
        Assert.DoesNotContain(_log.Entries, entry => string.Equals(entry.Message, "The API recorded a sign-in.", StringComparison.Ordinal));

        awake.Value = true;
        await UntilLoggedAsync("The API recorded a sign-in.");
    }



    [Fact]
    public async Task RecordAsync_when_the_api_refuses_logs_the_status_and_lets_the_person_in()
    {
        using var api = new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.Forbidden, "{}"));

        await Recorder(api, CancellationToken.None).RecordAsync(Person, _tokens, Scope);

        Assert.Equal
        (
            new LogEntry(LogLevel.Warning, "A sign-in is not recorded yet (the API answered 403); the person's next request after 00:01:00 tries again.", null),
            Assert.Single(_log.Entries)
        );
    }



    [Fact]
    public async Task RecordAsync_when_no_token_can_be_had_logs_only_the_name_of_the_failure()
    {
        using var api = new RecordingHttpHandler(_ => ApiAnswers.Recorded());

        await Recorder(api, CancellationToken.None).RecordAsync(Person, new RecordingTokenAcquisition(Token) { Refusal = new InvalidOperationException("ada@example.com") }, Scope);

        Assert.Empty(api.Requests);
        Assert.Equal
        (
            new LogEntry(LogLevel.Warning, "A sign-in is not recorded yet (InvalidOperationException); the person's next request after 00:01:00 tries again.", null),
            Assert.Single(_log.Entries)
        );
    }



    [Fact]
    public async Task RecordAsync_when_the_person_has_no_object_id_calls_nothing()
    {
        using var api = new RecordingHttpHandler(_ => ApiAnswers.Recorded());

        await Recorder(api, CancellationToken.None).RecordAsync(new ClaimsPrincipal(new ClaimsIdentity()), _tokens, Scope);

        Assert.Empty(api.Requests);
        Assert.Equal(new LogEntry(LogLevel.Warning, "A sign-in cannot be recorded: it carries no object id.", null), Assert.Single(_log.Entries));
    }



    [Fact]
    public async Task RecordIfDueAsync_when_the_first_call_failed_calls_again_after_the_interval_until_recorded()
    {
        var up = new StrongBox<bool>();
        using var api = new RecordingHttpHandler(_ => up.Value ? ApiAnswers.Recorded() : RecordingHttpHandler.Json(HttpStatusCode.InternalServerError, "{}"));
        var recorder = Recorder(api, CancellationToken.None);
        await recorder.RecordAsync(Person, _tokens, Scope);
        up.Value = true;

        _clock.Advance(SignInRecorder.RetryInterval - TimeSpan.FromTicks(1));
        await recorder.RecordIfDueAsync(Person, _tokens, Scope);
        Assert.Single(api.Requests);

        _clock.Advance(TimeSpan.FromTicks(1));
        await recorder.RecordIfDueAsync(Named("grace"), _tokens, Scope);
        await recorder.RecordIfDueAsync(new ClaimsPrincipal(new ClaimsIdentity()), _tokens, Scope);
        Assert.Single(api.Requests);

        await recorder.RecordIfDueAsync(Person, _tokens, Scope);
        await UntilLoggedAsync("The API recorded a sign-in.");
        Assert.Equal(2, api.Requests.Count);

        _clock.Advance(SignInRecorder.RetryInterval);
        await recorder.RecordIfDueAsync(Person, _tokens, Scope);
        Assert.Equal(2, api.Requests.Count);
    }



    [Fact]
    public async Task RecordIfDueAsync_when_a_call_is_under_way_starts_no_second_one_and_does_not_wait()
    {
        using var api = new RecordingHttpHandler(_ => ApiAnswers.Waking());
        var recorder = Recorder(api, CancellationToken.None);
        var signIn = recorder.RecordAsync(Person, _tokens, Scope);
        _clock.Advance(SignInRecorder.Grace);
        await signIn;
        var asked = new RecordingTokenAcquisition(Token);

        await recorder.RecordIfDueAsync(Person, asked, Scope);

        Assert.Null(asked.User);
    }



    [Fact]
    public async Task RecordAsync_when_the_host_is_stopping_ends_the_call()
    {
        using var api = new RecordingHttpHandler(_ => ApiAnswers.Recorded());
        using var stopping = new CancellationTokenSource();
        await stopping.CancelAsync();

        await Recorder(api, stopping.Token).RecordAsync(Person, _tokens, Scope);

        Assert.Empty(api.Requests);
        Assert.Contains("TaskCanceledException", Assert.Single(_log.Entries).Message, StringComparison.Ordinal);
    }



    private static ClaimsPrincipal Named(string id)
    {
        return new ClaimsPrincipal(new ClaimsIdentity([new Claim("oid", id)], "test"));
    }



    private SignInRecorder Recorder(RecordingHttpHandler api, CancellationToken stopping)
    {
        var services = new ServiceCollection();
        services
            .AddHttpClient(WebApi.HttpClientName, client => client.BaseAddress = new Uri("https://api.example.com/"))
            .ConfigurePrimaryHttpMessageHandler(() => api);

        return new SignInRecorder
        (
            services
                .BuildServiceProvider()
                .GetRequiredService<IHttpClientFactory>(),
            _clock,
            _log,
            stopping
        );
    }



    /// <summary>Moves the clock on until the call that runs by itself has logged its end.</summary>
    private async Task UntilLoggedAsync(string message)
    {
        while (!_log.Entries.Any(entry => string.Equals(entry.Message, message, StringComparison.Ordinal)))
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Yield();
        }
    }
}
