using System.Net;
using Microsoft.Extensions.Configuration;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Data;

namespace Wolfgang.Barefoot.Maintenance.Tests.Unit;

/// <summary>
/// Every <c>bf-maint</c> verb that opens the database refuses a SQL password for a server that is
/// not this machine, before it opens anything, and never writes the value (Barefoot#138).
/// </summary>
public sealed class MigratePasswordTests
{
    private const string Remote = "Server=tcp:barefoot.database.windows.net,1433;Database=barefoot;User Id=sa;Password=hunter2-secret";

    private static readonly string[] Status = ["migrate", "--status"];



    [Theory]
    [InlineData("migrate", "--status")]
    [InlineData("migrate")]
    [InlineData("grant-roles")]
    [InlineData("verify-schema")]
    [InlineData("assign-owner", "11111111-1111-1111-1111-111111111111")]
    public async Task RunAsync_when_the_password_is_for_another_machine_exits_Usage_without_quoting_it(params string[] args)
    {
        await using var schema = await TestSchema.CreateAsync([.. TestSchema.ShippedAll]);

        var run = await RunAsync(args, schema.Open, Remote);

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.Empty(run.Output);
        Assert.Equal
        (
            $"The connection string ConnectionStrings:Barefoot carries a password for a server that is not this machine. Connect with Authentication=Active Directory Default; a password is taken only for a SQL Server on this machine.{Environment.NewLine}",
            run.Error
        );
        Assert.DoesNotContain("hunter2", run.Error, StringComparison.Ordinal);
        Assert.DoesNotContain(run.Logged, line => $"{line.Message}{line.Exception}".Contains("hunter2", StringComparison.Ordinal));
        Assert.Empty(schema.ConnectionStrings);
    }



    [Fact]
    public async Task RunAsync_when_the_password_is_for_this_machine_opens_the_database()
    {
        // The shape scripts/check-migration.sh gives its throwaway SQL Server container.
        var local = $"Server={IPAddress.Loopback},14330;Database=barefoot;User Id=sa;Password=hunter2-secret";
        await using var schema = await TestSchema.CreateAsync([.. TestSchema.ShippedAll]);

        var run = await RunAsync(Status, schema.Open, local);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal([local], schema.ConnectionStrings);
    }



    private static async Task<HostRun> RunAsync(string[] args, Func<string, BarefootDbContext> openContext, string connectionString)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>("ConnectionStrings:Barefoot", connectionString)])
            .Build();

        return await HostRun.StartAsync(args, configuration, openContext);
    }
}
