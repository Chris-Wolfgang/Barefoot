using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// The digest store keeps a search's digest for a run, one delivery per address, and moves the
/// search to Aggregated in the same step; a second digest for the same search is not stored
/// (ADR 0006 §1; ADR 0012 §4). On SQLite.
/// </summary>
public sealed class DigestStoreTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid Mine = Id(10);

    private static readonly Guid Theirs = Id(11);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid MyPart = Id(50);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task ReadStageAsync_when_the_search_is_part_of_the_run_gives_its_stage()
    {
        await using var database = await SeededAsync(SearchRunStage.Downloaded);
        await using var context = database.NewContext();

        var stage = await new DigestStore(context).ReadStageAsync(RunId, Mine, CancellationToken.None);

        Assert.Equal(SearchRunStage.Downloaded, stage);
    }



    [Fact]
    public async Task ReadStageAsync_when_the_search_or_the_run_is_another_gives_nothing()
    {
        await using var database = await SeededAsync(SearchRunStage.Downloaded);
        await using var context = database.NewContext();
        var store = new DigestStore(context);

        Assert.Null(await store.ReadStageAsync(RunId, Theirs, CancellationToken.None));
        Assert.Null(await store.ReadStageAsync(Id(99), Mine, CancellationToken.None));
    }



    [Fact]
    public async Task StoreAsync_when_the_search_has_no_digest_stores_one_delivery_per_address()
    {
        await using var database = await SeededAsync(SearchRunStage.Downloaded);
        await using (var context = database.NewContext())
        {
            var stored = await new DigestStore(context).StoreAsync(Digest(), CancellationToken.None);

            Assert.True(stored);
        }

        await using var read = database.NewContext();
        var deliveries = await read
            .DigestDeliveries
            .OrderBy(delivery => delivery.RecipientAddress)
            .ToListAsync();

        Assert.Equal(2, deliveries.Count);
        Assert.NotEqual(deliveries[0].Id, deliveries[1].Id);
        Assert.Equal(["lee@example.com", "pat@example.com"], deliveries.Select(delivery => delivery.RecipientAddress));
        Assert.Equal([null, Owner], deliveries.Select(delivery => delivery.RecipientUserId));
        Assert.All
        (
            deliveries,
            delivery =>
            {
                Assert.NotEqual(Guid.Empty, delivery.Id);
                Assert.Equal(MyPart, delivery.MatrixRunId);
                Assert.Equal("Winter week: from $6,142", delivery.Subject);
                Assert.Equal("<p>From $6,142.</p>", delivery.HtmlBody);
                Assert.Equal("From $6,142.", delivery.TextBody);
                Assert.Equal(DeliveryStatus.Pending, delivery.Status);
                Assert.Equal(0, delivery.AttemptCount);
                Assert.Null(delivery.LastError);
                Assert.Equal(Now.AddMinutes(9), delivery.CreatedUtc);
                Assert.Null(delivery.SentUtc);
            }
        );
    }



    [Fact]
    public async Task StoreAsync_when_the_search_has_no_digest_moves_the_search_to_aggregated()
    {
        await using var database = await SeededAsync(SearchRunStage.Exploded);
        await using (var context = database.NewContext())
        {
            await new DigestStore(context).StoreAsync(Digest(), CancellationToken.None);
        }

        await using var read = database.NewContext();

        Assert.Equal(SearchRunStage.Aggregated, (await read.MatrixRuns.SingleAsync()).Stage);
    }



    [Theory]
    [InlineData(SearchRunStage.Aggregated)]
    [InlineData(SearchRunStage.Emailed)]
    public async Task StoreAsync_when_the_search_already_has_a_digest_stores_no_second_one(SearchRunStage stage)
    {
        await using var database = await SeededAsync(stage);
        await using (var context = database.NewContext())
        {
            var stored = await new DigestStore(context).StoreAsync(Digest(), CancellationToken.None);

            Assert.False(stored);
        }

        await using var read = database.NewContext();

        Assert.Empty(await read.DigestDeliveries.ToListAsync());
        Assert.Equal(stage, (await read.MatrixRuns.SingleAsync()).Stage);
    }



    [Fact]
    public async Task StoreAsync_when_another_call_stores_the_digest_between_its_read_and_its_write_stores_nothing_more()
    {
        await using var database = await SeededAsync(SearchRunStage.Downloaded);
        await using var overtaken = database.NewContextThatIsOvertakenBeforeItsTransaction
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                await new DigestStore(other).StoreAsync(Digest(), CancellationToken.None);
            }
        );

        var stored = await new DigestStore(overtaken).StoreAsync(Digest() with { Subject = "Another" }, CancellationToken.None);

        await using var read = database.NewContext();
        var deliveries = await read.DigestDeliveries.ToListAsync();
        Assert.False(stored);
        Assert.Equal(2, deliveries.Count);
        Assert.All(deliveries, delivery => Assert.Equal("Winter week: from $6,142", delivery.Subject));
        Assert.Null(overtaken.Database.CurrentTransaction);
    }



    [Fact]
    public async Task StoreAsync_when_called_twice_keeps_the_first_digest()
    {
        await using var database = await SeededAsync(SearchRunStage.Downloaded);
        await using (var first = database.NewContext())
        {
            await new DigestStore(first).StoreAsync(Digest(), CancellationToken.None);
        }

        await using (var second = database.NewContext())
        {
            var stored = await new DigestStore(second).StoreAsync(Digest() with { Subject = "Another" }, CancellationToken.None);

            Assert.False(stored);
        }

        await using var read = database.NewContext();
        var subjects = await read
            .DigestDeliveries
            .Select(delivery => delivery.Subject)
            .Distinct()
            .ToListAsync();

        Assert.Equal(["Winter week: from $6,142"], subjects);
    }



    [Fact]
    public async Task StoreAsync_when_the_search_is_not_part_of_the_run_throws()
    {
        await using var database = await SeededAsync(SearchRunStage.Downloaded);
        await using var context = database.NewContext();
        var store = new DigestStore(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.StoreAsync(Digest() with { SearchId = Theirs }, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("digest", () => store.StoreAsync(null!, CancellationToken.None));
    }



    [Fact]
    public void Constructor_when_the_context_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("context", () => new DigestStore(null!));
    }



    [Fact]
    public void DigestToStore_when_built_keeps_what_it_was_given()
    {
        var digest = Digest();

        Assert.Equal(RunId, digest.RunId);
        Assert.Equal(Mine, digest.SearchId);
        Assert.Equal(Now.AddMinutes(9), digest.CreatedUtc);
        Assert.Equal("Winter week: from $6,142", digest.Subject);
        Assert.Equal("<p>From $6,142.</p>", digest.HtmlBody);
        Assert.Equal("From $6,142.", digest.TextBody);
        Assert.Equal(Owner, digest.Addresses[0].UserId);
        Assert.Equal("pat@example.com", digest.Addresses[0].Address);
    }



    private static DigestToStore Digest()
    {
        return new DigestToStore
        {
            RunId = RunId,
            SearchId = Mine,
            CreatedUtc = Now.AddMinutes(9),
            Subject = "Winter week: from $6,142",
            HtmlBody = "<p>From $6,142.</p>",
            TextBody = "From $6,142.",
            Addresses =
            [
                new DigestAddress(Owner, "pat@example.com"),
                new DigestAddress(UserId: null, "lee@example.com"),
            ],
        };
    }



    private static async Task<TestDatabase> SeededAsync(SearchRunStage stage)
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.Add(Search(Mine, "Mine"));
        seed.SearchMatrices.Add(Search(Theirs, "Theirs"));
        seed.Runs.Add(new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Now });
        seed.MatrixRuns.Add
        (
            new MatrixRun
            {
                Id = MyPart,
                RunId = RunId,
                SearchMatrixId = Mine,
                FirstCheckIn = new DateOnly(2027, 1, 9),
                LastCheckIn = new DateOnly(2027, 2, 8),
                Stage = stage,
            }
        );
        await seed.SaveChangesAsync();

        return database;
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
