using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Configurations;
using Wolfgang.Barefoot.Data.Digests;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// Digests made at the same moment for the same address are read in the order of their ids, and an
/// error too long for its column is cut to the column's length (ADR 0006 §1). On SQLite.
/// </summary>
public sealed class DeliveryStoreOrderTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid RunId = Id(40);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task ReadPendingAsync_when_two_digests_share_a_moment_and_an_address_gives_the_lower_id_first()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var pending = await new DeliveryStore(context).ReadPendingAsync(RunId, CancellationToken.None);

        Assert.Equal
        (
            [Id(70), Id(71)],
            pending.Select(delivery => delivery.Id)
        );
    }



    [Fact]
    public async Task RecordFailedAsync_when_the_error_is_longer_than_its_column_keeps_the_column_length()
    {
        await using var database = await SeededAsync();
        await using (var context = database.NewContext())
        {
            await new DeliveryStore(context).RecordFailedAsync(Id(70), new string('x', ColumnLengths.ErrorText + 1), CancellationToken.None);
        }

        await using var check = database.NewContext();
        var stored = await check.DigestDeliveries.SingleAsync(delivery => delivery.Id == Id(70));

        Assert.Equal(new string('x', ColumnLengths.ErrorText), stored.LastError);
    }



    [Fact]
    public async Task RecordFailedAsync_when_the_error_fills_its_column_keeps_all_of_it()
    {
        await using var database = await SeededAsync();
        await using (var context = database.NewContext())
        {
            await new DeliveryStore(context).RecordFailedAsync(Id(70), new string('y', ColumnLengths.ErrorText), CancellationToken.None);
        }

        await using var check = database.NewContext();
        var stored = await check.DigestDeliveries.SingleAsync(delivery => delivery.Id == Id(70));

        Assert.Equal(new string('y', ColumnLengths.ErrorText), stored.LastError);
    }



    [Fact]
    public void MaxErrorLength_when_compared_with_the_error_column_is_the_same_length()
    {
        Assert.Equal(ColumnLengths.ErrorText, InMemoryDeliveryStore.MaxErrorLength);
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Lee Example", Email = "lee@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.AddRange(Search(Id(10), "First"), Search(Id(11), "Second"));
        seed.Runs.Add(new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Now });
        seed.MatrixRuns.AddRange(Part(Id(50), Id(10)), Part(Id(51), Id(11)));
        seed.DigestDeliveries.AddRange
        (
            Delivery(Id(71), Id(51), "pat@example.com"),
            Delivery(Id(70), Id(50), "Pat@example.com")
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static DigestDelivery Delivery(Guid id, Guid partId, string address)
    {
        return new DigestDelivery
        {
            Id = id,
            MatrixRunId = partId,
            RecipientAddress = address,
            Subject = "Winter week: 3 matches from $4,800",
            HtmlBody = $"<p>{address}</p>",
            TextBody = $"To {address}",
            Status = DeliveryStatus.Pending,
            AttemptCount = 0,
            CreatedUtc = Now,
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
