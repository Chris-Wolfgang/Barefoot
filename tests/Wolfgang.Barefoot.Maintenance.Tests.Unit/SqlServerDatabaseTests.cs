using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Wolfgang.AuditTrail;
using Wolfgang.Barefoot.Data.Readiness;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Maintenance.Tests.Unit;

/// <summary>
/// The connection options of ADR 0001 §1. No test here opens a connection.
/// </summary>
public sealed class SqlServerDatabaseTests
{
    private const string ConnectionString = "Server=db.example.com;Database=barefoot;Connect Timeout=5";



    [Fact]
    public void Open_when_given_a_connection_string_gives_a_context_on_SQL_Server()
    {
        using var context = SqlServerDatabase.Open(ConnectionString, TestClock.Create());

        Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer", context.Database.ProviderName);
    }



    [Fact]
    public void Open_when_given_a_connection_string_keeps_its_server_and_database_and_waits_90_seconds_to_connect()
    {
        using var context = SqlServerDatabase.Open(ConnectionString, TestClock.Create());

        var connection = new SqlConnectionStringBuilder(context.Database.GetConnectionString());

        Assert.Equal("db.example.com", connection.DataSource);
        Assert.Equal("barefoot", connection.InitialCatalog);
        Assert.Equal(90, connection.ConnectTimeout);
    }



    [Theory]
    [InlineData("")]
    [InlineData(";Encrypt=False")]
    [InlineData(";Encrypt=Optional")]
    public void Open_when_given_a_connection_string_always_encrypts_the_connection(string encryption)
    {
        using var context = SqlServerDatabase.Open(ConnectionString + encryption, TestClock.Create());

        var connection = new SqlConnectionStringBuilder(context.Database.GetConnectionString());

        Assert.Equal(SqlConnectionEncryptOption.Mandatory, connection.Encrypt);
    }



    [Fact]
    public void CatalogQuery_when_read_gives_one_Value_column_leaves_the_history_table_out_and_names_the_collation()
    {
        var query = SqlServerDatabase.CatalogQuery;

        Assert.StartsWith("SELECT CAST(N'table ' + t.name + N'|' AS nvarchar(max)) AS [Value]", query, StringComparison.Ordinal);
        Assert.Equal(3, Count(query, "t.name <> N'__EFMigrationsHistory'"));
        Assert.Equal(3, Count(query, "UNION ALL"));
        Assert.Equal(2, Count(query, " COLLATE DATABASE_DEFAULT"));
        Assert.DoesNotContain("{", query, StringComparison.Ordinal);
    }



    [Fact]
    public void CatalogQuery_when_read_names_the_binary_collation_of_a_column_that_has_it_and_no_other()
    {
        var query = SqlServerDatabase.CatalogQuery;

        Assert.Contains
        (
            "CASE WHEN c.collation_name = N'Latin1_General_100_BIN2' THEN N' collate Latin1_General_100_BIN2' ELSE N'' END",
            query,
            StringComparison.Ordinal
        );
        Assert.Equal(1, Count(query, "collation_name"));
    }



    private static int Count(string text, string part)
    {
        return text.Split(part).Length - 1;
    }



    [Fact]
    public void ScriptPreamble_when_read_turns_quoted_identifiers_on_in_a_batch_of_its_own()
    {
        Assert.Equal("SET QUOTED_IDENTIFIER ON;\nGO\n\n", SqlServerDatabase.ScriptPreamble);
    }



    [Fact]
    public void Roles_when_read_asks_whether_the_server_is_Azure_SQL_Database()
    {
        Assert.Equal
        (
            "SELECT CASE WHEN CAST(SERVERPROPERTY('EngineEdition') AS int) = 5 THEN 1 ELSE 0 END AS [Value]",
            SqlServerDatabase.Roles.CanGrantQuery
        );
        Assert.Equal("not Azure SQL Database", SqlServerDatabase.Roles.WhyNot);
    }



    [Fact]
    public void Roles_when_read_makes_the_user_barefoot_api_once_and_adds_it_to_the_reader_and_writer_roles_once()
    {
        Assert.Equal("barefoot-api", SqlServerDatabase.ApiUserName);
        Assert.Equal
        (
            [
                "IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'barefoot-api') CREATE USER [barefoot-api] FROM EXTERNAL PROVIDER;",
                "IF IS_ROLEMEMBER(N'db_datareader', N'barefoot-api') = 0 ALTER ROLE [db_datareader] ADD MEMBER [barefoot-api];",
                "IF IS_ROLEMEMBER(N'db_datawriter', N'barefoot-api') = 0 ALTER ROLE [db_datawriter] ADD MEMBER [barefoot-api];",
            ],
            SqlServerDatabase.Roles.Statements
        );
    }



    [Fact]
    public void Open_when_given_a_connection_string_gives_commands_60_seconds()
    {
        using var context = SqlServerDatabase.Open(ConnectionString, TestClock.Create());

        Assert.Equal(60, context.Database.GetCommandTimeout());
    }



    [Fact]
    public void Open_when_given_a_connection_string_retries_a_failed_command()
    {
        using var context = SqlServerDatabase.Open(ConnectionString, TestClock.Create());

        var strategy = Assert.IsType<SqlServerRetryingExecutionStrategy>(context.Database.CreateExecutionStrategy());

        Assert.True(strategy.RetriesOnFailure);
    }



    [Fact]
    public void Open_when_the_connection_string_is_not_one_throws_ArgumentException()
    {
        Assert.Throws<ArgumentException>(() => SqlServerDatabase.Open("NotAKeyword=1", TestClock.Create()));
    }



    [Fact]
    public void AdditionalTransientErrorNumbers_when_read_holds_4060_alone()
    {
        Assert.Equal([4060], SqlServerDatabase.AdditionalTransientErrorNumbers);
    }



    [Fact]
    public void Constants_when_read_are_the_defaults_of_ADR_0001()
    {
        Assert.Equal(90, SqlServerDatabase.ConnectTimeoutSeconds);
        Assert.Equal(60, SqlServerDatabase.CommandTimeoutSeconds);
        Assert.Equal(8, SqlServerDatabase.MaxRetryCount);
        Assert.Equal(20, SqlServerDatabase.MaxRetryDelaySeconds);
    }



    [Fact]
    public void Offline_when_called_gives_a_context_on_SQL_Server_that_names_no_database()
    {
        using var context = SqlServerDatabase.Offline();

        Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer", context.Database.ProviderName);
        Assert.Null(context.Database.GetConnectionString());
    }



    [Fact]
    public void Open_when_called_puts_a_recorder_of_connection_failures_in_the_options()
    {
        using var context = SqlServerDatabase.Open(ConnectionString, TestClock.Create());

        var recorder = ConnectionFailureRecorder.Of(context);

        Assert.NotNull(recorder);
        Assert.Null(recorder.Last);
    }



    [Fact]
    public void Open_when_called_turns_the_audit_trail_on_once()
    {
        using var context = TestSchema.OpenSqlServer(ConnectionString);

        var interceptors = context
            .GetService<IDbContextOptions>()
            .FindExtension<CoreOptionsExtension>()!
            .Interceptors!;

        Assert.Single(interceptors.OfType<AuditSaveChangesInterceptor>());
    }



    [Fact]
    public void Open_when_given_no_clock_throws()
    {
        var thrown = Assert.Throws<ArgumentNullException>(() => SqlServerDatabase.Open(ConnectionString, null!));

        Assert.Equal("clock", thrown.ParamName);
    }



    [Fact]
    public void AuditName_when_read_is_the_name_of_the_tool()
    {
        Assert.Equal("bf-maint", SqlServerDatabase.AuditName);
    }



    [Fact]
    public async Task ErrorNumbers_when_the_exception_is_SQL_Servers_lists_the_number_of_each_error()
    {
        // What the client throws when nothing listens on the port. No server is involved, and the
        // test does not depend on which number the client gives the error.
        await using var connection = new SqlConnection
        (
            "Server=tcp:127.0.0.1,1;Database=none;User Id=nobody;Password=none;Connect Timeout=2;ConnectRetryCount=0;Encrypt=True"
        );
        var refused = await Assert.ThrowsAsync<SqlException>(() => connection.OpenAsync());

        var numbers = SqlServerDatabase.ErrorNumbers(refused).ToList();

        Assert.Equal(refused.Errors.Count, numbers.Count);
        Assert.Contains(refused.Number, numbers);
    }



    [Fact]
    public void ErrorNumbers_when_the_exception_is_not_SQL_Servers_lists_none()
    {
        Assert.Empty(SqlServerDatabase.ErrorNumbers(new InvalidOperationException("42119")));
    }
}
