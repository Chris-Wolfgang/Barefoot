using Microsoft.Extensions.Configuration;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Data;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Maintenance.Tests.Unit;

/// <summary>
/// A connection string whose keys are known but whose Boolean or number cannot be read, made into a
/// context by the real <see cref="SqlServerDatabase.Open"/>: the builder throws
/// <see cref="FormatException"/> for it, not <see cref="ArgumentException"/> (issue #904).
/// </summary>
public sealed class MalformedConnectionStringTests
{
    private const string NotValid = "The connection string ConnectionStrings:Barefoot is not a valid connection string.";

    private static readonly string[] Status = ["migrate", "--status"];



    [Theory]
    [InlineData("Server=db.example.com;Database=barefoot;TrustServerCertificate=ture", "ture")]
    [InlineData("Server=db.example.com;Database=barefoot;Connect Timeout=abc", "abc")]
    [InlineData("Server=db.example.com;Database=barefoot;Max Pool Size=lots", "lots")]
    public async Task RunAsync_when_a_value_in_the_connection_string_cannot_be_read_exits_Usage_without_quoting_it
    (
        string connectionString,
        string value
    )
    {
        var run = await RunAsync(connectionString);

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.Empty(run.Output);
        Assert.Equal($"{NotValid}{Environment.NewLine}", run.Error);
        Assert.DoesNotContain(value, run.Error, StringComparison.Ordinal);
        Assert.DoesNotContain(run.Logged, line => line.Message.Contains(value, StringComparison.Ordinal));
    }



    [Fact]
    public async Task RunAsync_when_the_Encrypt_value_is_not_an_option_still_exits_Usage()
    {
        var run = await RunAsync("Server=db.example.com;Database=barefoot;Encrypt=maybe");

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.Empty(run.Output);
        Assert.Equal($"{NotValid}{Environment.NewLine}", run.Error);
    }



    private static async Task<HostRun> RunAsync(string connectionString)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>("ConnectionStrings:Barefoot", connectionString)])
            .Build();

        return await HostRun.StartAsync
        (
            Status,
            configuration,
            Open,
            CancellationToken.None
        );
    }



    private static BarefootDbContext Open(string connectionString) =>
        SqlServerDatabase.Open(connectionString, TestClock.Create());
}
