using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// The delivery store narrows the list of digests by status, run, owner and address (DESIGN §12,
/// Deliveries; Barefoot#119). On SQLite.
/// </summary>
public sealed class DeliveryStoreFilterTests
{
    private static readonly Guid Lee = Id(1);

    private static readonly Guid Kim = Id(2);

    private static readonly Guid RunId = Id(40);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    private static readonly Guid OtherRunId = Id(41);



    [Theory]
    [MemberData(nameof(Filters))]
    public async Task ListAsync_when_narrowed_by_status_run_owner_or_address_keeps_only_those_digests(DigestFilter filter, int[] expected)
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        Assert.True(DigestLists.TryResolve(new PageRequest(), out var query));
        var page = await new DeliveryStore(context).ListAsync(Visibility.EveryOwner, filter, query!, CancellationToken.None);

        Assert.Equal
        (
            expected.Select(Id).Order(),
            page.Items.Select(item => item.Id).Order()
        );
    }



    public static TheoryData<DigestFilter, int[]> Filters => new()
    {
        { new DigestFilter(Status: DeliveryStatus.Failed), [61, 62] },
        { new DigestFilter(Status: DeliveryStatus.Sent), [63] },
        { new DigestFilter(RunId: OtherRunId), [64] },
        { new DigestFilter(OwnerId: Kim), [62, 64] },
        { new DigestFilter(Address: " KIM@example.com "), [62] },
        { new DigestFilter(UndeliveredOnly: true, OwnerId: Lee), [61, 65] },
        { new DigestFilter(Address: "  "), [61, 62, 63, 64, 65] },
    };



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.AddRange
        (
            new AppUser { Oid = Lee, DisplayName = "Lee Example", Email = "lee@example.com", LastSeenUtc = Now },
            new AppUser { Oid = Kim, DisplayName = "Kim Example", Email = "kim@example.com", LastSeenUtc = Now }
        );
        seed.SearchMatrices.AddRange(Search(Id(10), "Lee's", Lee), Search(Id(11), "Kim's", Kim));
        seed.Runs.AddRange
        (
            new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.Complete, StartedUtc = Now },
            new Run { Id = OtherRunId, Trigger = "schedule", Status = RunStatus.Complete, StartedUtc = Now.AddDays(-1) }
        );
        seed.MatrixRuns.AddRange(Part(Id(50), RunId, Id(10)), Part(Id(51), RunId, Id(11)), Part(Id(52), OtherRunId, Id(11)));
        seed.DigestDeliveries.AddRange
        (
            Delivery(Id(61), Id(50), "lee@example.com", DeliveryStatus.Failed, Now),
            Delivery(Id(62), Id(51), "kim@example.com", DeliveryStatus.Failed, Now),
            Delivery(Id(63), Id(50), "lee@example.com", DeliveryStatus.Sent, Now),
            Delivery(Id(64), Id(52), "pat@example.com", DeliveryStatus.Pending, Now),
            Delivery(Id(65), Id(50), "sam@example.com", DeliveryStatus.Pending, Now)
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static DigestDelivery Delivery(Guid id, Guid partId, string address, DeliveryStatus status, DateTimeOffset createdUtc)
    {
        return new DigestDelivery
        {
            Id = id,
            MatrixRunId = partId,
            RecipientAddress = address,
            Subject = "Winter week: 3 matches from $4,800",
            HtmlBody = "<p>From $4,800.</p>",
            TextBody = "From $4,800.",
            Status = status,
            AttemptCount = status == DeliveryStatus.Pending ? 0 : 1,
            LastError = status == DeliveryStatus.Failed ? "The connection timed out." : null,
            SentUtc = status == DeliveryStatus.Sent ? createdUtc : null,
            CreatedUtc = createdUtc,
        };
    }



    private static MatrixRun Part(Guid id, Guid runId, Guid searchId)
    {
        return new MatrixRun
        {
            Id = id,
            RunId = runId,
            SearchMatrixId = searchId,
            FirstCheckIn = new DateOnly(2027, 1, 9),
            LastCheckIn = new DateOnly(2027, 1, 9),
            Stage = SearchRunStage.Aggregated,
        };
    }



    private static SearchMatrix Search(Guid id, string name, Guid ownerId)
    {
        return new SearchMatrix
        {
            Id = id,
            OwnerId = ownerId,
            Name = name,
            NormalizedName = SearchMatrix.NormalizeName(name),
            Brand = Brand.Sandals,
            Status = SearchStatus.Active,
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.Recurring,
            CreatedUtc = Now,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
