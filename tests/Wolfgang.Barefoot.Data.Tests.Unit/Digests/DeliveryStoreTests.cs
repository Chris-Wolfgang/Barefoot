using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Configurations;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// The delivery store reads the digests of a run that wait to be sent and records how sending each
/// went (ADR 0006 §1). On SQLite.
/// </summary>
public sealed class DeliveryStoreTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid Stranger = Id(2);

    private static readonly Guid Mine = Id(10);

    private static readonly Guid Theirs = Id(11);

    private static readonly Guid Foreign = Id(12);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid OtherRunId = Id(41);

    private static readonly Guid MyPart = Id(50);

    private static readonly Guid TheirPart = Id(51);

    private static readonly Guid OtherRunPart = Id(52);

    private static readonly Guid ForeignPart = Id(53);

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
    public async Task RecordSentAsync_when_the_digest_waits_marks_it_sent_with_one_more_attempt()
    {
        await using var database = await SeededAsync();
        var sentUtc = Now.AddMinutes(5);

        await using (var context = database.NewContext())
        {
            Assert.True(await new DeliveryStore(context).RecordSentAsync(Id(64), sentUtc, CancellationToken.None));
        }

        await using var check = database.NewContext();
        var delivery = await check.DigestDeliveries.SingleAsync(row => row.Id == Id(64));
        Assert.Equal(DeliveryStatus.Sent, delivery.Status);
        Assert.Equal(2, delivery.AttemptCount);
        Assert.Equal(sentUtc, delivery.SentUtc);
        Assert.Null(delivery.LastError);
    }



    [Fact]
    public async Task RecordSentAsync_when_other_digests_of_the_search_are_not_sent_leaves_the_stage()
    {
        await using var database = await SeededAsync();

        await using (var context = database.NewContext())
        {
            await new DeliveryStore(context).RecordSentAsync(Id(60), Now, CancellationToken.None);
        }

        await using var check = database.NewContext();
        Assert.Equal(SearchRunStage.Aggregated, (await check.MatrixRuns.SingleAsync(part => part.Id == MyPart)).Stage);
    }



    [Fact]
    public async Task RecordSentAsync_when_it_is_the_last_digest_of_the_search_moves_the_search_to_emailed()
    {
        await using var database = await SeededAsync();

        await using (var context = database.NewContext())
        {
            var store = new DeliveryStore(context);
            await store.RecordSentAsync(Id(62), Now, CancellationToken.None);
            await store.RecordSentAsync(Id(62), Now.AddHours(1), CancellationToken.None);
            await store.RecordSentAsync(Id(65), Now, CancellationToken.None);
        }

        await using var check = database.NewContext();
        Assert.Equal(SearchRunStage.Emailed, (await check.MatrixRuns.SingleAsync(part => part.Id == TheirPart)).Stage);
        Assert.Equal(SearchRunStage.Emailed, (await check.MatrixRuns.SingleAsync(part => part.Id == OtherRunPart)).Stage);
        Assert.Equal(SearchRunStage.Aggregated, (await check.MatrixRuns.SingleAsync(part => part.Id == MyPart)).Stage);
    }



    [Fact]
    public async Task RecordFailedAsync_when_the_digest_waits_marks_it_failed_with_the_error()
    {
        await using var database = await SeededAsync();

        await using (var context = database.NewContext())
        {
            Assert.True(await new DeliveryStore(context).RecordFailedAsync(Id(60), "The mailbox is full.", CancellationToken.None));
        }

        await using var check = database.NewContext();
        var delivery = await check.DigestDeliveries.SingleAsync(row => row.Id == Id(60));
        Assert.Equal(DeliveryStatus.Failed, delivery.Status);
        Assert.Equal(1, delivery.AttemptCount);
        Assert.Equal("The mailbox is full.", delivery.LastError);
        Assert.Null(delivery.SentUtc);
    }



    [Fact]
    public async Task RecordFailedAsync_when_the_digest_was_sent_before_keeps_it_sent_and_records_the_error()
    {
        await using var database = await SeededAsync();

        await using (var context = database.NewContext())
        {
            await new DeliveryStore(context).RecordFailedAsync(Id(63), "The server refused the message.", CancellationToken.None);
        }

        await using var check = database.NewContext();
        var delivery = await check.DigestDeliveries.SingleAsync(row => row.Id == Id(63));
        Assert.Equal(DeliveryStatus.Sent, delivery.Status);
        Assert.Equal(2, delivery.AttemptCount);
        Assert.Equal("The server refused the message.", delivery.LastError);
    }



    [Theory]
    [InlineData(ColumnLengths.ErrorText, ColumnLengths.ErrorText)]
    [InlineData(ColumnLengths.ErrorText + 1, ColumnLengths.ErrorText)]
    public async Task RecordFailedAsync_when_the_error_is_at_or_over_the_stored_length_keeps_what_fits(int length, int kept)
    {
        await using var database = await SeededAsync();

        await using (var context = database.NewContext())
        {
            await new DeliveryStore(context).RecordFailedAsync(Id(60), new string('x', length), CancellationToken.None);
        }

        await using var check = database.NewContext();
        var stored = await check.DigestDeliveries.SingleAsync(row => row.Id == Id(60));

        Assert.Equal(new string('x', kept), stored.LastError);
    }



    [Fact]
    public async Task RecordSentAsync_when_there_is_no_such_delivery_says_so_and_changes_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new DeliveryStore(context);

        Assert.False(await store.RecordSentAsync(Id(99), Now, CancellationToken.None));
        Assert.False(await store.RecordFailedAsync(Id(99), "No such delivery.", CancellationToken.None));
        Assert.Equal(3, (await store.ReadPendingAsync(RunId, CancellationToken.None)).Count);
    }



    [Fact]
    public async Task RecordFailedAsync_when_the_error_is_blank_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<ArgumentException>
        (
            "error",
            () => new DeliveryStore(context).RecordFailedAsync(Id(60), " ", CancellationToken.None)
        );
    }



    [Fact]
    public async Task ReadAsync_when_the_caller_owns_the_search_gives_the_delivery_whole()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var stored = await new DeliveryStore(context).ReadAsync(Id(64), Visibility.OnlyOf(Owner), CancellationToken.None);

        Assert.NotNull(stored);
        Assert.Equal(Id(64), stored.Delivery.Id);
        Assert.Equal(Mine, stored.Delivery.SearchId);
        Assert.Equal(RunId, stored.Delivery.RunId);
        Assert.Equal("failed@example.com", stored.Delivery.RecipientAddress);
        Assert.Equal("Winter week: 3 matches from $4,800", stored.Delivery.Subject);
        Assert.Equal(DeliveryStatus.Failed, stored.Delivery.Status);
        Assert.Equal(1, stored.Delivery.AttemptCount);
        Assert.Equal(Now, stored.Delivery.CreatedUtc);
        Assert.Null(stored.Delivery.SentUtc);
        Assert.Equal("<p>failed@example.com</p>", stored.HtmlBody);
        Assert.Equal("To failed@example.com", stored.TextBody);
    }



    [Fact]
    public async Task ReadAsync_when_the_search_is_someone_elses_gives_it_to_an_admin_only()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new DeliveryStore(context);

        Assert.Null(await store.ReadAsync(Id(66), Visibility.OnlyOf(Owner), CancellationToken.None));
        Assert.Null(await store.ReadAsync(Id(66), Visibility.Nothing, CancellationToken.None));
        Assert.Equal(Now, (await store.ReadAsync(Id(66), Visibility.EveryOwner, CancellationToken.None))!.Delivery.SentUtc);
        Assert.NotNull(await store.ReadAsync(Id(66), Visibility.OnlyOf(Stranger), CancellationToken.None));
    }



    [Fact]
    public async Task ReadAsync_when_there_is_no_such_delivery_gives_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        Assert.Null(await new DeliveryStore(context).ReadAsync(Id(99), Visibility.EveryOwner, CancellationToken.None));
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
        seed.AppUsers.Add(new AppUser { Oid = Stranger, DisplayName = "Kim Example", Email = "kim@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.AddRange(Search(Mine, "Mine"), Search(Theirs, "Theirs"), Search(Foreign, "Foreign", Stranger));
        seed.Runs.AddRange
        (
            new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Now },
            new Run { Id = OtherRunId, Trigger = "schedule", Status = RunStatus.Complete, StartedUtc = Now.AddDays(-1) }
        );
        seed.MatrixRuns.AddRange
        (
            Part(MyPart, RunId, Mine),
            Part(TheirPart, RunId, Theirs),
            Part(OtherRunPart, OtherRunId, Mine),
            Part(ForeignPart, RunId, Foreign)
        );
        seed.DigestDeliveries.AddRange
        (
            Delivery(Id(61), MyPart, "sam@example.com", DeliveryStatus.Pending, Now),
            Delivery(Id(60), MyPart, "lee@example.com", DeliveryStatus.Pending, Now),
            Delivery(Id(62), TheirPart, "pat@example.com", DeliveryStatus.Pending, Now.AddMinutes(1)),
            Delivery(Id(63), MyPart, "sent@example.com", DeliveryStatus.Sent, Now),
            Delivery(Id(64), MyPart, "failed@example.com", DeliveryStatus.Failed, Now),
            Delivery(Id(65), OtherRunPart, "lee@example.com", DeliveryStatus.Pending, Now.AddDays(-1)),
            Delivery(Id(66), ForeignPart, "kim@example.com", DeliveryStatus.Sent, Now)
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



    private static SearchMatrix Search(Guid id, string name, Guid? ownerId = null)
    {
        return new SearchMatrix
        {
            Id = id,
            OwnerId = ownerId ?? Owner,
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
