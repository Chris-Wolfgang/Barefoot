using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Data;
using Wolfgang.Barefoot.Api.Digests;
using Wolfgang.Barefoot.Api.Mail;
using Wolfgang.Barefoot.Api.Readiness;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Entities;
using Terms = Wolfgang.Barefoot.Core.Users.Terms;
using Wolfgang.Barefoot.Data;
using Wolfgang.Barefoot.Data.Audit;
using Wolfgang.Barefoot.Data.Readiness;
using Wolfgang.Barefoot.Data.Schema;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// The real API host in memory over an empty SQLite database, and the real <see cref="ApiClient.ApiClient"/>
/// calling it (ADR 0010 §5). The database lives as long as the host.
/// </summary>
internal sealed class ContractHost : IAsyncDisposable
{
    /// <summary>The day the host and the client both think it is.</summary>
    public static readonly DateTimeOffset Today = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>The one resort in the database.</summary>
    public static readonly Guid ResortId = new("7d1c4f0e-5b8a-4c2e-9f61-3a0b2d4e6f81");

    private readonly SqliteConnection _connection;

    private readonly WebApplicationFactory<Program> _factory;

    private readonly string _pickupFolder;



    private ContractHost(SqliteConnection connection, WebApplicationFactory<Program> factory, FakeTimeProvider clock, string pickupFolder)
    {
        _connection = connection;
        _factory = factory;
        Clock = clock;
        _pickupFolder = pickupFolder;
    }



    /// <summary>The clock of the host and of the client; moving it on passes the client's waits.</summary>
    public FakeTimeProvider Clock { get; }



    /// <summary>
    /// Starts a host whose database is ready, or one whose readiness never ends when
    /// <paramref name="ready"/> is <see langword="false"/>.
    /// </summary>
    /// <param name="signedIn">Whether every call is signed in, by the local sign-in.</param>
    /// <param name="ready">Whether the database reads as ready.</param>
    public static async Task<ContractHost> StartAsync(bool signedIn = true, bool ready = true)
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var clock = TestClock.At(Today);
        var readiness = Readiness(ready, clock);
        var pickupFolder = Path.Combine(Path.GetTempPath(), "barefoot-contract-" + Guid.NewGuid().ToString("N"));

        var factory = new ApiTestHost()
            .WithWebHostBuilder
            (
                builder =>
                {
                    // A finished search's digest links to the web UI.
                    builder.UseSetting(DigestOptions.WebUiBaseUrlKey, "https://web.example.test/");

                    // Sent digests land as files in a folder of this host's own, deleted with the host.
                    builder.UseSetting(MailOptions.PickupFolderKey, pickupFolder);

                    if (signedIn)
                    {
                        builder.UseSetting(SignIn.ModeKey, nameof(SignInMode.Local));
                    }

                    builder.ConfigureTestServices
                    (
                        services =>
                        {
                            services.AddSingleton(readiness);
                            services.AddSingleton<TimeProvider>(clock);
                            services.RemoveAll<DbContextOptions<BarefootDbContext>>();
                            services.RemoveAll<IDbContextOptionsConfiguration<BarefootDbContext>>();
                            services.AddDbContext<BarefootDbContext>
                            (
                                (provider, options) => options
                                    .UseSqlite(connection)
                                    .UseAuditTrail
                                    (
                                        new CallerAuditUserProvider(ApiDatabase.AuditName, provider.GetRequiredService<ICaller>()),
                                        clock
                                    )
                            );
                        }
                    );
                }
            );

        var host = new ContractHost(connection, factory, clock, pickupFolder);
        await host.CreateTablesAsync();

        return host;
    }



    /// <summary>A bare HTTP client of the host, for a route no <see cref="ApiClient.ApiClient"/> method calls.</summary>
    public HttpClient Http()
    {
        return _factory.CreateClient();
    }



    /// <summary>A client of the host, signed in with a fixed token.</summary>
    public ApiClient.ApiClient Client()
    {
        return ApiClient.ApiClient.Create(_factory.CreateClient(), new FixedTokenProvider("token"), Clock);
    }



    /// <summary>
    /// Changes the database directly and saves, for rows no operation of the API writes, such as the
    /// issues the scraper raises.
    /// </summary>
    /// <param name="change">Adds or changes rows on a context of the host.</param>
    public async Task ChangeDatabaseAsync(Action<BarefootDbContext> change)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<BarefootDbContext>();

        change(context);
        await context.SaveChangesAsync();
    }



    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _connection.DisposeAsync();

        if (Directory.Exists(_pickupFolder))
        {
            Directory.Delete(_pickupFolder, recursive: true);
        }
    }



    private static DatabaseReadiness Readiness(bool ready, TimeProvider clock)
    {
        var current = SchemaProbe.Compare(["001_a"], ["001_a"]);
        var readiness = new DatabaseReadiness
        (
            _ => ready ? Task.FromResult(current) : throw new TimeoutException("The database is waking."),
            new FreeQuotaClassifier(FreeQuotaClassifier.DefaultErrorNumbers, FreeQuotaClassifier.DefaultMessagePattern, ApiReadiness.ErrorNumbersOf),
            clock
        );

        if (ready)
        {
            // The probe answers at once, so the check that starts it leaves the readiness Ready.
            readiness.Check();
        }

        return readiness;
    }



    private async Task CreateTablesAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<BarefootDbContext>();

        await context.Database.EnsureCreatedAsync();

        // The local sign-in is the seeded Unassigned user; a search needs an owner who accepted the terms.
        var unassigned = await context.AppUsers.SingleAsync(user => user.Oid == AppUser.UnassignedOid);
        unassigned.DisclaimerVersionAccepted = Terms.CurrentVersion;

        // The seed has no address, and a finished search mails its owner a digest.
        unassigned.Email = "owner@example.test";

        // A search runs only with a resort to search.
        context.Resorts.Add
        (
            new Resort
            {
                Id = ResortId,
                Code = "RES1",
                Name = "Example Bay Resort",
                Brand = Brand.Sandals,
                Island = "Example Island",
                FirstSeenUtc = Today,
            }
        );

        // A run searches only a resort that is online from now on.
        context.ResortSpans.Add
        (
            new ResortSpan
            {
                Id = new Guid("2b3c4d5e-6f7a-4b8c-9d0e-1f2a3b4c5d6e"),
                ResortId = ResortId,
                Status = ResortSpanStatus.Online,
            }
        );
        await context.SaveChangesAsync();
    }
}
