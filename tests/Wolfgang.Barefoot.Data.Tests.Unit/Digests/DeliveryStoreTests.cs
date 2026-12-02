using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// The delivery store reads the digests of a run that wait to be sent (ADR 0006 §1). On SQLite.
/// </summary>
public sealed class DeliveryStoreTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid Mine = Id(10);

    private static readonly Guid Theirs = Id(11);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid OtherRunId = Id(41);

    private static readonly Guid MyPart = Id(50);

    private static readonly Guid TheirPart = Id(51);

    private static readonly Guid OtherRunPart = Id(52);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task ReadPendingAsync_when_digests_wait_gives_each_as_it_is_stored_with_its_search()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var pending = await new DeliveryStore(context).ReadPendingAsync(RunId, CancellationToken.None);

        var first = pending[0];
        Assert.Equal(Id(60), first.Id);
        Assert.Equal(Mine, first.SearchId);
        Assert.Equal("lee@example.com", first.Address);
        Assert.Equal("Winter week: 3 matches from $4,800", first.Subject);
        Assert.Equal("<p>lee@example.com</p>", first.HtmlBody);
        Assert.Equal("To lee@example.com", first.TextBody);
    }



    [Fact]
    public async Task ReadPendingAsync_when_digests_wait_gives_the_oldest_first_and_then_by_address()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var pending = await new DeliveryStore(context).ReadPendingAsync(RunId, CancellationToken.None);

        Assert.Equal(["lee@example.com", "sam@example.com", "pat@example.com"], pending.Select(delivery => delivery.Address));
        Assert.Equal([Mine, Mine, Theirs], pending.Select(delivery => delivery.SearchId));
    }



    [Fact]
    public async Task ReadPendingAsync_when_a_digest_was_sent_or_failed_leaves_it_out()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var pending = await new DeliveryStore(context).ReadPendingAsync(RunId, CancellationToken.None);

        Assert.DoesNotContain(pending, delivery => delivery.Address is "sent@example.com" or "failed@example.com");
    }



    [Fact]
    public async Task ReadPendingAsync_when_the_run_is_another_gives_only_its_own()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new DeliveryStore(context);

        Assert.Equal(Id(65), Assert.Single(await store.ReadPendingAsync(OtherRunId, CancellationToken.None)).Id);
        Assert.Empty(await store.ReadPendingAsync(Id(99), CancellationToken.None));
    }



    [Fact]
    public void Constructor_when_the_database_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("context", () => new DeliveryStore(null!));
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Lee Example", Email = "lee@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.AddRange(Search(Mine, "Mine"), Search(Theirs, "Theirs"));
        seed.Runs.AddRange
        (
            new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Now },
            new Run { Id = OtherRunId, Trigger = "schedule", Status = RunStatus.Complete, StartedUtc = Now.AddDays(-1) }
        );
        seed.MatrixRuns.AddRange(Part(MyPart, RunId, Mine), Part(TheirPart, RunId, Theirs), Part(OtherRunPart, OtherRunId, Mine));
        seed.DigestDeliveries.AddRange
        (
            Delivery(Id(61), MyPart, "sam@example.com", DeliveryStatus.Pending, Now),
            Delivery(Id(60), MyPart, "lee@example.com", DeliveryStatus.Pending, Now),
            Delivery(Id(62), TheirPart, "pat@example.com", DeliveryStatus.Pending, Now.AddMinutes(1)),
            Delivery(Id(63), MyPart, "sent@example.com", DeliveryStatus.Sent, Now),
            Delivery(Id(64), MyPart, "failed@example.com", DeliveryStatus.Failed, Now),
            Delivery(Id(65), OtherRunPart, "lee@example.com", DeliveryStatus.Pending, Now.AddDays(-1))
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static DigestDelivery Delivery
    (
        Guid id,
        Guid partId,
        string address,
        DeliveryStatus status,
        DateTimeOffset createdUtc
    )
    {
        return new DigestDelivery
        {
            Id = id,
            MatrixRunId = partId,
            RecipientAddress = address,
            Subject = "Winter week: 3 matches from $4,800",
            HtmlBody = $"<p>{address}</p>",
            TextBody = $"To {address}",
            Status = status,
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



    private static SearchMatrix Search(Guid id, string name)
    {
        return new SearchMatrix
        {
            Id = id,
            OwnerId = Owner,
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
