using Wolfgang.Barefoot.Api.Readiness;
using Wolfgang.Barefoot.Data.Readiness;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Readiness;

public sealed class ConnectionLossReporterTests
{
    [Fact]
    public async Task ConnectionFailed_when_the_host_is_ready_sends_it_back_to_Unknown()
    {
        var readiness = await Readinesses.AfterAsync(_ => Task.FromResult(Readinesses.Current));

        new ConnectionLossReporter(readiness).ConnectionFailed(null!, null!);

        Assert.Equal(ReadinessState.Unknown, readiness.State);
    }



    [Fact]
    public async Task ConnectionFailedAsync_when_the_host_is_ready_sends_it_back_to_Unknown()
    {
        var readiness = await Readinesses.AfterAsync(_ => Task.FromResult(Readinesses.Current));

        await new ConnectionLossReporter(readiness).ConnectionFailedAsync(null!, null!, CancellationToken.None);

        Assert.Equal(ReadinessState.Unknown, readiness.State);
    }



    [Fact]
    public void Ctor_when_given_no_readiness_throws()
    {
        Assert.Throws<ArgumentNullException>("readiness", () => new ConnectionLossReporter(null!));
    }
}
