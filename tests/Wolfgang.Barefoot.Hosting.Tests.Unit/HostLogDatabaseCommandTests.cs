using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Hosting.Tests.Unit;

/// <summary>
/// EF Core's database commands are logged from Warning up only (DESIGN §14; Barefoot#142).
/// The log writes to the stderr of the process, so the tests replace it and run apart from every other test.
/// </summary>
#pragma warning disable RS0030 // The console sink writes to the stderr of the process and to nothing else, so these tests replace it and put it back.
[Collection("Process console")]
public sealed class HostLogDatabaseCommandTests : IDisposable
{
    private const string Commands = "Microsoft.EntityFrameworkCore.Database.Command";

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"barefoot-{Guid.NewGuid():N}");

    private readonly TextWriter _processError = Console.Error;

    private readonly StringWriter _error = new();



    public HostLogDatabaseCommandTests()
    {
        Directory.CreateDirectory(_root);
        Console.SetError(_error);
    }



    /// <inheritdoc />
    public void Dispose()
    {
        Console.SetError(_processError);
        _error.Dispose();
        Directory.Delete(_root, recursive: true);
    }



    [Fact]
    public void DatabaseCommandCategory_when_read_is_the_category_EF_Core_logs_commands_under()
    {
        Assert.Equal(Commands, HostLog.DatabaseCommandCategory);
    }



    [Fact]
    public async Task Start_when_a_database_command_logs_at_information_writes_it_nowhere()
    {
        using (var log = Start())
        {
            log.Factory.CreateLogger(Commands).LogInformation("Executed DbCommand");
        }

        Assert.Empty(await LinesAsync());
        Assert.Equal(string.Empty, _error.ToString());
    }



    [Fact]
    public async Task Start_when_a_database_command_logs_a_warning_writes_it_to_the_file_and_to_stderr()
    {
        using (var log = Start())
        {
            log.Factory.CreateLogger(Commands).LogWarning("A command took 9 s");
        }

        var line = Assert.Single(await LinesAsync());
        Assert.EndsWith($"Z [WRN] {Commands}: A command took 9 s", line, StringComparison.Ordinal);
        Assert.Equal($"[WRN] A command took 9 s{Environment.NewLine}", _error.ToString());
    }



    [Fact]
    public async Task Start_when_another_ef_core_category_logs_at_information_writes_it_to_the_file()
    {
        using (var log = Start())
        {
            log.Factory.CreateLogger("Microsoft.EntityFrameworkCore.Migrations").LogInformation("Applying migration");
        }

        Assert.EndsWith("Applying migration", Assert.Single(await LinesAsync()), StringComparison.Ordinal);
    }



    private HostLog Start()
    {
        return HostLog.Start(new HostLogOptions("bf-maint", _root, TestClock.AtUtc(2026, 11, 26, 9, 30)));
    }



    private async Task<IReadOnlyList<string>> LinesAsync()
    {
        return await File.ReadAllLinesAsync(Path.Combine(_root, "bf-maint-20261126.log"));
    }
}
#pragma warning restore RS0030
