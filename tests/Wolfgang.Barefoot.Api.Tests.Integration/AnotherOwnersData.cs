using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Data;
using Wolfgang.Barefoot.Api.Digests;
using Wolfgang.Barefoot.Api.Mail;
using Wolfgang.Barefoot.Api.Readiness;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data;
using Wolfgang.Barefoot.Data.Audit;
using Wolfgang.Barefoot.Data.Readiness;
using Wolfgang.Barefoot.Data.Schema;
using Wolfgang.Barefoot.TestKit;
using Terms = Wolfgang.Barefoot.Core.Users.Terms;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

/// <summary>
/// The real API host in memory over a SQLite database that holds one owner's search with everything
/// hanging off it (a run of it, its results, a flight set, a digest, an open issue), and an Editor who
/// owns nothing (Barefoot#60). Every call is signed in by the local sign-in, which passes every
/// permission gate; who the services see as the caller is <see cref="Caller"/>, switched between the
/// owner and the Editor. Each list the Editor can read is answered once before the owner's data exists.
/// </summary>
public sealed class AnotherOwnersData : IAsyncLifetime, IDisposable
{
    /// <summary>The Editor, who owns nothing.</summary>
    public static readonly Guid EditorId = new("50000000-0000-4000-8000-000000000001");

    /// <summary>The one resort in the database.</summary>
    public static readonly Guid ResortId = new("7d1c4f0e-5b8a-4c2e-9f61-3a0b2d4e6f81");

    private static readonly DateTimeOffset Today = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly Regex TraceId = new("\"traceId\":\"[^\"]*\"", RegexOptions.None, TimeSpan.FromSeconds(1));

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    private readonly string _pickupFolder = Path.Combine(Path.GetTempPath(), "barefoot-owners-" + Guid.NewGuid().ToString("N"));

    private WebApplicationFactory<Program>? _factory;



    /// <summary>Who the services see as the caller of every request.</summary>
    public TestCaller Caller { get; } = new();



    /// <summary>The host; started by <see cref="InitializeAsync"/>.</summary>
    internal WebApplicationFactory<Program> Factory => _factory!;



    /// <summary>The owner's search.</summary>
    public SearchResponse Search { get; private set; } = null!;



    /// <summary>The owner's search's part of the run.</summary>
    public Guid SearchRunId { get; private set; }



    /// <summary>A flight set the run looked up for the owner's search.</summary>
    public Guid FlightSetId { get; private set; }



    /// <summary>The digest the owner's search mailed.</summary>
    public Guid DigestId { get; private set; }



    /// <summary>An open issue of the owner.</summary>
    public Guid IssueId { get; } = new("0f4e2b1a-6c3d-4e5f-8a9b-1c2d3e4f5a6b");



    /// <summary>What the Editor read from each list route before the owner had any data, by route key.</summary>
    public IReadOnlyDictionary<string, string> ListsBefore { get; private set; } = new Dictionary<string, string>(StringComparer.Ordinal);



    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        // Made here so the clean-up in Dispose always has a folder to delete.
        Directory.CreateDirectory(_pickupFolder);

        await _connection.OpenAsync();

        var clock = TestClock.At(Today);
        var current = SchemaProbe.Compare(["001_a"], ["001_a"]);
        var readiness = new DatabaseReadiness
        (
            _ => Task.FromResult(current),
            new FreeQuotaClassifier(FreeQuotaClassifier.DefaultErrorNumbers, FreeQuotaClassifier.DefaultMessagePattern, ApiReadiness.ErrorNumbersOf),
            clock
        );
        await readiness.WaitUntilReadyAsync(CancellationToken.None);

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder
            (
                builder =>
                {
                    builder.UseSetting(DigestOptions.WebUiBaseUrlKey, "https://web.example.test/");
                    builder.UseSetting(MailOptions.PickupFolderKey, _pickupFolder);
                    builder.UseSetting(SignIn.ModeKey, nameof(SignInMode.Local));
                    builder.ConfigureTestServices
                    (
                        services =>
                        {
                            services.AddSingleton(readiness);
                            services.AddSingleton<TimeProvider>(clock);
                            services.RemoveAll<ICaller>();
                            services.RemoveAll<ICallerIdentity>();
                            services.AddSingleton<ICaller>(Caller);
                            services.AddSingleton<ICallerIdentity>(Caller);
                            services.RemoveAll<DbContextOptions<BarefootDbContext>>();
                            services.RemoveAll<IDbContextOptionsConfiguration<BarefootDbContext>>();
                            services.AddDbContext<BarefootDbContext>
                            (
                                (provider, options) => options
                                    .UseSqlite(_connection)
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

        await CreateTablesAsync();

        AsEditor();
        await Client().Users.SignInAsync(CancellationToken.None);
        ListsBefore = await ReadListsAsync();

        AsOwner();
        await SeedOwnerAsync();
        AsEditor();
    }



    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
    }



    /// <inheritdoc />
    public void Dispose()
    {
        _connection.Dispose();

        Directory.Delete(_pickupFolder, recursive: true);
    }



    /// <summary>Makes every following call the Editor's.</summary>
    public void AsEditor()
    {
        Caller.PersonId = EditorId;
        Caller.Roles = [AppRoles.Editor];
        Caller.DisplayName = "Example Editor";
        Caller.Email = "editor@example.test";
    }



    /// <summary>Makes every following call the owner's: the seeded Unassigned user, an Admin.</summary>
    public void AsOwner()
    {
        Caller.PersonId = AppUser.UnassignedOid;
        Caller.Roles = [AppRoles.Admin];
        Caller.DisplayName = AppUser.UnassignedDisplayName;
        Caller.Email = "owner@example.test";
    }



    /// <summary>
    /// Sends <paramref name="request"/> and answers its status, media type and body, with the trace id
    /// blanked and <paramref name="askedFor"/> written as <c>{id}</c>, so two answers compare by what
    /// they say.
    /// </summary>
    /// <param name="request">The request to send.</param>
    /// <param name="askedFor">The id the request names.</param>
    public async Task<string> AnswerAsync(HttpRequestMessage request, Guid askedFor)
    {
        using var http = Factory.CreateClient();
        using var response = await http.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        var said = TraceId
            .Replace(body, "\"traceId\":\"\"")
            .Replace(askedFor.ToString(), "{id}", StringComparison.OrdinalIgnoreCase);

        return $"{(int)response.StatusCode} {response.Content.Headers.ContentType?.MediaType} {said}";
    }



    /// <summary>What the Editor reads from each list route now, by route key.</summary>
    public async Task<IReadOnlyDictionary<string, string>> ReadListsAsync()
    {
        var read = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (key, path) in OwnerScopedRoutes.Lists)
        {
            using var request = new HttpRequestMessage(new HttpMethod(key.Split(' ')[0]), path);
            read[key] = await AnswerAsync(request, Guid.Empty);
        }

        return read;
    }



    private ApiClient.ApiClient Client()
    {
        return ApiClient.ApiClient.Create(Factory.CreateClient(), new FixedTokenProvider("token"), TestClock.At(Today));
    }



    private async Task SeedOwnerAsync()
    {
        var client = Client();
        var created = await client.Searches.CreateAsync
        (
            new SearchDefinition
            {
                Name = "Winter",
                Brand = Brand.Sandals,
                ResortIds = [ResortId],
                NightCount = 7,
                AdultCount = 2,
                WindowKind = WindowKind.OneTime,
                FirstCheckIn = new DateOnly(2027, 1, 10),
                LastCheckIn = new DateOnly(2027, 1, 20),
            },
            ownerId: null,
            CancellationToken.None
        );
        var active = await client.Searches.ActivateAsync(created.Id, created.Version, CancellationToken.None);
        var run = await client.Runs.StartAsync(new StartRunRequest("scheduled"), CancellationToken.None);

        while (await client.Runs.ClaimLookupAsync(run.Id, new ClaimRequest("worker-1"), CancellationToken.None) is { } lookup)
        {
            await client.Runs.ReportRoomsAsync(run.Id, lookup.RequestId, new RoomsResult(lookup.Attempt, [], null), CancellationToken.None);
        }

        await client.Runs.CompleteSearchAsync(run.Id, active.Id, CancellationToken.None);

        Search = await client.Searches.GetAsync(active.Id, CancellationToken.None);
        SearchRunId = Assert.Single((await client.Results.ListRunsAsync(active.Id, new PageRequest(), CancellationToken.None)).Items).SearchRunId;
        DigestId = Assert.Single((await client.Digests.ListMineAsync(new DigestFilter(), new PageRequest(), CancellationToken.None)).Items).Id;
        FlightSetId = await SeedFlightSetAsync(run.Id);
        await SeedIssueAsync();
    }



    private async Task<Guid> SeedFlightSetAsync(Guid runId)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<BarefootDbContext>();
        var item = await context
            .SearchItems
            .OrderBy(candidate => candidate.Id)
            .FirstAsync();
        var origin = Airport("8c1d2e3f-4a5b-4c6d-8e7f-9a0b1c2d3e4f", "ORG");
        var gateway = Airport("9d2e3f4a-5b6c-4d7e-8f9a-0b1c2d3e4f5a", "GTW");
        var flightSet = new FlightSet
        {
            Id = new Guid("3c4d5e6f-7a8b-4c9d-8e0f-1a2b3c4d5e6f"),
            RunId = runId,
            OriginAirportId = origin.Id,
            GatewayAirportId = gateway.Id,
            DepartDate = new DateOnly(2027, 1, 10),
            ReturnDate = new DateOnly(2027, 1, 17),
            Cabin = Cabin.Economy,
            AdultCount = 2,
            Status = WorkStatus.Pending,
        };

        context.Airports.AddRange(origin, gateway);
        context.FlightSets.Add(flightSet);
        context.SearchItemFlightSets.Add
        (
            new SearchItemFlightSet
            {
                Id = new Guid("4d5e6f7a-8b9c-4d0e-8f1a-2b3c4d5e6f7a"),
                SearchItemId = item.Id,
                FlightSetId = flightSet.Id,
            }
        );
        await context.SaveChangesAsync();

        return flightSet.Id;
    }



    private async Task SeedIssueAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<BarefootDbContext>();

        context.OpenIssues.Add
        (
            new OpenIssue
            {
                Id = IssueId,
                UserId = AppUser.UnassignedOid,
                Kind = IssueKind.WindowPassed,
                Subject = "Winter",
                ResolvesWhen = "the window is moved",
                RaisedUtc = Today,
            }
        );
        await context.SaveChangesAsync();
    }



    private static Airport Airport(string id, string code)
    {
        return new Airport
        {
            Id = new Guid(id),
            Code = code,
            Name = $"Example {code} Airport",
            City = "Example City",
            Country = "Example Country",
            IsDeparture = true,
            IsGateway = true,
            FirstSeenUtc = Today,
        };
    }



    private async Task CreateTablesAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<BarefootDbContext>();

        await context.Database.EnsureCreatedAsync();

        // The owner is the seeded Unassigned user; a search needs an owner who accepted the terms, and
        // a finished search mails its owner a digest.
        var owner = await context.AppUsers.SingleAsync(user => user.Oid == AppUser.UnassignedOid);
        owner.DisclaimerVersionAccepted = Terms.CurrentVersion;
        owner.Email = "owner@example.test";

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
