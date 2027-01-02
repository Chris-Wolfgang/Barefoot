using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolfgang.AuditTrail;
using Wolfgang.Barefoot.Api.Data;
using Wolfgang.Barefoot.Api.Readiness;
using Wolfgang.Barefoot.Data;
using Wolfgang.Barefoot.Data.Readiness;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Data;

/// <summary>The database as <see cref="ApiHost.Create"/> registers it. No connection is opened.</summary>
public sealed class ApiDatabaseTests
{
    [Fact]
    public async Task Create_when_the_connection_is_set_registers_an_encrypted_sql_server_context_by_the_options()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example;Database=Barefoot;Encrypt=False;Connect Timeout=5", "--Database:CommandTimeoutSeconds=45"]);
        using var scope = app.Services.CreateScope();

        var context = scope.ServiceProvider.GetRequiredService<BarefootDbContext>();
        var connection = new SqlConnectionStringBuilder(context.Database.GetConnectionString());

        Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer", context.Database.ProviderName);
        Assert.Equal("db.example", connection.DataSource);
        Assert.Equal(SqlConnectionEncryptOption.Mandatory, connection.Encrypt);
        Assert.Equal(90, connection.ConnectTimeout);
        Assert.Equal(45, context.Database.GetCommandTimeout());
    }



    [Fact]
    public async Task Create_when_the_connection_is_set_audits_changes_and_records_no_failures()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);
        using var scope = app.Services.CreateScope();

        var context = scope.ServiceProvider.GetRequiredService<BarefootDbContext>();
        var interceptors = context
            .GetService<IDbContextOptions>()
            .FindExtension<CoreOptionsExtension>()!
            .Interceptors!
            .ToList();

        Assert.DoesNotContain(interceptors, interceptor => interceptor is ConnectionFailureRecorder);
        Assert.Contains(interceptors, interceptor => interceptor is AuditSaveChangesInterceptor);
    }



    [Fact]
    public async Task Create_when_the_connection_is_set_reports_a_lost_connection_to_the_readiness_of_the_host()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);
        using var scope = app.Services.CreateScope();

        var context = scope.ServiceProvider.GetRequiredService<BarefootDbContext>();
        var interceptors = context
            .GetService<IDbContextOptions>()
            .FindExtension<CoreOptionsExtension>()!
            .Interceptors!;

        Assert.Single(interceptors.OfType<ConnectionLossReporter>());
    }



    [Fact]
    public async Task Create_when_the_connection_is_not_set_refuses_to_start_with_the_key_named()
    {
        await using var app = ApiHost.Create(["--environment=Production"]);

        var thrown = Assert.Throws<OptionsValidationException>(() => app.Services.GetRequiredService<IStartupValidator>().Validate());

        Assert.Equal(["ConnectionStrings:Barefoot is not set."], thrown.Failures);
    }



    [Fact]
    public void AddDatabase_when_given_no_builder_throws()
    {
        Assert.Throws<ArgumentNullException>("builder", () => ApiDatabase.AddDatabase(null!));
    }
}
