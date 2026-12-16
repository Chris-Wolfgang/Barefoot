using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// A request to start a run, claim its work or abort it that leaves out the text it needs is
/// refused with a sentence that says what is missing, before any run is read.
/// </summary>
public sealed class RunRequestMessageTests
{
    private static readonly Guid RunId = Guid.Parse("00000000-0000-4000-8000-000000000040");

    private readonly InMemoryRunStore _store = new();

    private readonly InMemorySettings _settings = new();



    [Fact]
    public async Task StartAsync_when_the_trigger_is_blank_says_a_run_needs_one()
    {
        var starter = new RunStarter(_store, _settings, TestClock.Create(), new RunNotices(new InMemoryRunNoticeStore(), new InMemoryIssueStore()));

        var thrown = await Assert.ThrowsAsync<ArgumentException>("request", () => starter.StartAsync(new StartRunRequest(" "), CancellationToken.None));

        Assert.StartsWith("A run needs to say what started it.", thrown.Message, StringComparison.Ordinal);
    }



    [Fact]
    public async Task ClaimLookupAsync_when_the_worker_is_blank_says_a_claim_needs_one()
    {
        var claims = new RunClaims(_store, _settings, TestClock.Create());

        var thrown = await Assert.ThrowsAsync<ArgumentException>("request", () => claims.ClaimLookupAsync(RunId, new ClaimRequest(" "), CancellationToken.None));

        Assert.StartsWith("A claim needs the name of the worker.", thrown.Message, StringComparison.Ordinal);
    }



    [Fact]
    public async Task AbortAsync_when_the_reason_is_blank_says_an_abort_needs_one()
    {
        var ending = new RunEnding(_store, _settings, TestClock.Create());

        var thrown = await Assert.ThrowsAsync<ArgumentException>("request", () => ending.AbortAsync(RunId, new AbortRunRequest(" "), CancellationToken.None));

        Assert.StartsWith("An abort needs a reason.", thrown.Message, StringComparison.Ordinal);
    }
}
