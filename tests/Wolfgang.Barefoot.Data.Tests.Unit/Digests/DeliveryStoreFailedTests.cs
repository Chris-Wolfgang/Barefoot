using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// The delivery store lists the failed deliveries of every owner, for "retry all failed"
/// (DESIGN §12, Deliveries; Barefoot#119). On SQLite.
/// </summary>
public sealed class DeliveryStoreFailedTests
{
    private static readonly Guid Lee = Id(1);

    private static readonly Guid Kim = Id(2);

    private static readonly Guid RunId = Id(40);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task ReadFailedAsync_when_digests_of_several_owners_failed_lists_only_those_oldest_first()
    {
        await using var database = await TestDatabase.CreateAsync();

        await using (var seed = database.NewContext())
        {
            seed.AppUsers.AddRange
            (
                new AppUser { Oid = Lee, DisplayName = "Lee Example", Email = "lee@example.com", LastSeenUtc = Now },
                new AppUser { Oid = Kim, DisplayName = "Kim Example", Email = "kim@example.com", LastSeenUtc = Now }
            );
            seed.SearchMatrices.AddRange(Search(Id(10), "Lee's", Lee), Search(Id(11), "Kim's", Kim));
            seed.Runs.Add(new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.Complete, StartedUtc = Now });
            seed.MatrixRuns.AddRange(Part(Id(50), Id(10)), Part(Id(51), Id(11)));
            seed.DigestDeliveries.AddRange
            (
                Delivery(Id(63), Id(50), DeliveryStatus.Failed, Now.AddMinutes(5)),
                Delivery(Id(62), Id(51), DeliveryStatus.Failed, Now),
                Delivery(Id(61), Id(50), DeliveryStatus.Failed, Now),
                Delivery(Id(64), Id(50), DeliveryStatus.Sent, Now),
                Delivery(Id(65), Id(51), DeliveryStatus.Pending, Now)
            );
            await seed.SaveChangesAsync();
        }

        await using var context = database.NewContext();
        var failed = await new DeliveryStore(context).ReadFailedAsync(CancellationToken.None);

        Assert.Equal([Id(61), Id(62), Id(63)], failed);
    }



    private static DigestDelivery Delivery(Guid id, Guid partId, DeliveryStatus status, DateTimeOffset createdUtc)
    {
        return new DigestDelivery
        {
            Id = id,
            MatrixRunId = partId,
            RecipientAddress = "lee@example.com",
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



    private static MatrixRun Part(Guid id, Guid searchId)
    {
        return new MatrixRun
        {
            Id = id,
            RunId = RunId,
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
