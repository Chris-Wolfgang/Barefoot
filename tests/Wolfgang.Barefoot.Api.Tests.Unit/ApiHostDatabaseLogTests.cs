using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// EF Core's database commands are logged from Warning up only (DESIGN §14; Barefoot#142).
/// </summary>
public sealed class ApiHostDatabaseLogTests
{
    private static readonly string Commands = DbLoggerCategory.Database.Command.Name;



    [Fact]
    public void QuietDatabaseCommands_when_a_command_logs_at_information_drops_it()
    {
        using var services = Logging();

        Assert.False(services.GetRequiredService<ILoggerFactory>().CreateLogger(Commands).IsEnabled(LogLevel.Information));
    }



    [Fact]
    public void QuietDatabaseCommands_when_a_command_logs_a_warning_keeps_it()
    {
        using var services = Logging();

        Assert.True(services.GetRequiredService<ILoggerFactory>().CreateLogger(Commands).IsEnabled(LogLevel.Warning));
    }



    [Fact]
    public void QuietDatabaseCommands_when_another_category_logs_at_information_keeps_it()
    {
        using var services = Logging();

        Assert.True(services.GetRequiredService<ILoggerFactory>().CreateLogger("Wolfgang.Barefoot.Api").IsEnabled(LogLevel.Information));
    }



    [Fact]
    public async Task Create_when_the_api_is_built_logs_database_commands_from_warning_up()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(Commands);

        Assert.False(logger.IsEnabled(LogLevel.Information));
        Assert.True(logger.IsEnabled(LogLevel.Warning));
    }



    private static ServiceProvider Logging() =>
        new ServiceCollection()
            .AddLogging
            (
                logging =>
                {
                    logging.AddSimpleConsole();
                    ApiHost.QuietDatabaseCommands(logging);
                }
            )
            .BuildServiceProvider();
}
