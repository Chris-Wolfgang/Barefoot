using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.SystemStatus;
using Wolfgang.Barefoot.Data.SystemStatus;

namespace Wolfgang.Barefoot.Data.Tests.Unit.SystemStatus;

/// <summary>
/// The System dashboard's counts (DESIGN §12, Budget and health; Barefoot#115). On SQLite.
/// </summary>
public sealed class SystemStatusStoreTests
{
    private static readonly DateTimeOffset MonthStart = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly Guid Lee = Id(1);

    private static readonly Guid Kim = Id(2);

    private static readonly Guid Pat = Id(3);



    [Fact]
    public async Task ReadCountsAsync_when_the_month_has_digests_searches_and_airports_counts_each()
    {
        await using var database = await TestDatabase.CreateAsync();

        await using (var seed = database.NewContext())
        {
            seed.AppUsers.AddRange(User(Lee, "lee@example.com"), User(Kim, "kim@example.com"), User(Pat, "pat@example.com"));
            seed.SearchMatrices.AddRange
            (
                Search(Id(10), "Lee one", Lee, SearchStatus.Active),
                Search(Id(11), "Lee two", Lee, SearchStatus.Active),
                Search(Id(12), "Kim one", Kim, SearchStatus.Active),
                Search(Id(13), "Pat one", Pat, SearchStatus.Draft),
                Search(Id(14), "Pat two", Pat, SearchStatus.Inactive)
            );
            seed.Runs.Add(new Run { Id = Id(40), Trigger = "schedule", Status = RunStatus.Complete, StartedUtc = MonthStart.AddDays(-2) });
            seed.MatrixRuns.Add(new MatrixRun { Id = Id(50), RunId = Id(40), SearchMatrixId = Id(10), FirstCheckIn = new DateOnly(2027, 1, 9), LastCheckIn = new DateOnly(2027, 1, 9), Stage = SearchRunStage.Aggregated });
            seed.DigestDeliveries.AddRange
            (
                Delivery(61, DeliveryStatus.Sent, MonthStart.AddDays(-1), sentUtc: MonthStart),
                Delivery(62, DeliveryStatus.Sent, MonthStart.AddDays(-1), sentUtc: MonthStart.AddTicks(-1)),
                Delivery(63, DeliveryStatus.Failed, MonthStart, sentUtc: null),
                Delivery(64, DeliveryStatus.Failed, MonthStart.AddTicks(-1), sentUtc: null),
                Delivery(65, DeliveryStatus.Pending, MonthStart.AddDays(1), sentUtc: null)
            );
            seed.Airports.AddRange(Airport(Id(70), "AAA", "America/New_York"), Airport(Id(71), "BBB", null), Airport(Id(72), "CCC", null));
            await seed.SaveChangesAsync();
        }

        await using var context = database.NewContext();
        var counts = await new SystemStatusStore(context).ReadCountsAsync(MonthStart, CancellationToken.None);

        Assert.Equal(new DashboardCounts(1, 1, 3, 2, 3, 2), counts);
    }



    [Fact]
    public void Constructor_when_given_no_context_throws()
    {
        Assert.Throws<ArgumentNullException>("context", () => new SystemStatusStore(null!));
    }



    private static AppUser User(Guid oid, string email)
    {
        return new AppUser { Oid = oid, DisplayName = email, Email = email, LastSeenUtc = MonthStart };
    }



    private static SearchMatrix Search(Guid id, string name, Guid ownerId, SearchStatus status)
    {
        return new SearchMatrix
        {
            Id = id,
            OwnerId = ownerId,
            Name = name,
            NormalizedName = SearchMatrix.NormalizeName(name),
            Brand = Brand.Sandals,
            Status = status,
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.Recurring,
            CreatedUtc = MonthStart,
        };
    }



    private static DigestDelivery Delivery(int number, DeliveryStatus status, DateTimeOffset createdUtc, DateTimeOffset? sentUtc)
    {
        return new DigestDelivery
        {
            Id = Id(number),
            MatrixRunId = Id(50),
            RecipientAddress = "lee@example.com",
            Subject = "Winter week",
            HtmlBody = "<p>Hi.</p>",
            TextBody = "Hi.",
            Status = status,
            AttemptCount = status == DeliveryStatus.Pending ? 0 : 1,
            LastError = status == DeliveryStatus.Failed ? "The connection timed out." : null,
            SentUtc = sentUtc,
            CreatedUtc = createdUtc,
        };
    }



    private static Airport Airport(Guid id, string code, string? timeZoneId)
    {
        return new Airport
        {
            Id = id,
            Code = code,
            Name = code + " Field",
            City = "Alphaville",
            Country = "Exampleland",
            TimeZoneId = timeZoneId,
            FirstSeenUtc = MonthStart,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
