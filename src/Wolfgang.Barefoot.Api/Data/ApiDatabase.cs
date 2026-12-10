using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.Readiness;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Data;
using Wolfgang.Barefoot.Data.Audit;
using Wolfgang.Barefoot.Data.Readiness;

namespace Wolfgang.Barefoot.Api.Data;

/// <summary>
/// The API's <see cref="BarefootDbContext"/>: SQL Server by <see cref="DatabaseOptions"/>, the
/// connection always encrypted, failures recorded and reported to readiness, and every change audited under
/// <see cref="AuditName"/> on behalf of the caller of the request (ADR 0005).
/// </summary>
internal static class ApiDatabase
{
    /// <summary>The application the audit trail names as the user of the API's changes.</summary>
    public const string AuditName = "bf-api";



    /// <summary>
    /// Binds and validates <see cref="DatabaseOptions"/> (checked when the host starts) and registers a
    /// scoped <see cref="BarefootDbContext"/>. It opens no connection.
    /// </summary>
    public static void AddDatabase(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder
            .Services
            .AddOptions<DatabaseOptions>()
            .BindConfiguration(DatabaseOptions.SectionName)
            .Configure<IConfiguration>((options, configuration) => options.ConnectionString = configuration.GetConnectionString(DatabaseOptions.ConnectionStringName))
            .ValidateOnStart();

        builder
            .Services
            .AddSingleton<IValidateOptions<DatabaseOptions>, DatabaseOptionsValidator>()
            .AddDbContext<BarefootDbContext>(Configure);
    }



    private static void Configure(IServiceProvider services, DbContextOptionsBuilder options)
    {
        var database = services.GetRequiredService<IOptions<DatabaseOptions>>().Value;

        // The string is set first, so the two settings after it replace whatever it says.
        var connection = new SqlConnectionStringBuilder
        {
            ConnectionString = database.ConnectionString,
            ConnectTimeout = database.ConnectTimeoutSeconds,
            Encrypt = SqlConnectionEncryptOption.Mandatory,
        };

        options
            .UseSqlServer
            (
                connection.ConnectionString,
                sqlServer => sqlServer
                    .EnableRetryOnFailure(database.MaxRetryCount, TimeSpan.FromSeconds(database.MaxRetryDelaySeconds), database.AdditionalTransientErrorNumbers)
                    .CommandTimeout(database.CommandTimeoutSeconds)
            )
            .AddInterceptors
            (
                new ConnectionFailureRecorder(),
                new ConnectionLossReporter(services.GetRequiredService<DatabaseReadiness>())
            )
            .UseAuditTrail
            (
                new CallerAuditUserProvider(AuditName, services.GetRequiredService<ICaller>()),
                services.GetRequiredService<TimeProvider>()
            );
    }
}
