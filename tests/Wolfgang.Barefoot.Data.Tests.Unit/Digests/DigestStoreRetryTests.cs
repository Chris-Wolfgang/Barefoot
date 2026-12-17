using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Audit;
using Wolfgang.Barefoot.Data.Digests;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// A digest whose save fails in a way that passes is stored at the next attempt once, not once per
/// attempt: what the failed attempt added is not saved again. On SQLite, with a strategy that
/// retries a time-out.
/// </summary>
public sealed class DigestStoreRetryTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid Mine = Id(10);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid MyPart = Id(50);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task StoreAsync_when_the_first_save_fails_in_a_way_that_passes_stores_one_delivery_per_address()
    {
        await using var database = await SeededAsync();

        await using (var context = database.NewRetryingAuditedContext(new SystemAuditUserProvider("bf-digests"), TestClock.At(Now), new FailsFirstSave()))
        {
            Assert.True(await new DigestStore(context).StoreAsync(Digest(), CancellationToken.None));
        }

        await using var read = database.NewContext();
        Assert.Equal
        (
            ["lee@example.com", "pat@example.com"],
            await read
                .DigestDeliveries
                .OrderBy(delivery => delivery.RecipientAddress)
                .Select(delivery => delivery.RecipientAddress)
                .ToListAsync()
        );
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



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.Add
        (
            new SearchMatrix
            {
                Id = Mine,
                OwnerId = Owner,
                Name = "Mine",
                NormalizedName = SearchMatrix.NormalizeName("Mine"),
                Brand = Brand.Sandals,
                Status = SearchStatus.Active,
                NightCount = 7,
                AdultCount = 2,
                WindowKind = WindowKind.Recurring,
                CreatedUtc = Now,
            }
        );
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
                Stage = SearchRunStage.Downloaded,
            }
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }



    /// <summary>Fails the first save of a session with an error the strategy retries.</summary>
    private sealed class FailsFirstSave : SaveChangesInterceptor
    {
        private bool _hasFailed;



        public override ValueTask<InterceptionResult<int>> SavingChangesAsync
        (
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            if (!_hasFailed)
            {
                _hasFailed = true;

                throw new TimeoutException("The database did not answer in time.");
            }

            return ValueTask.FromResult(result);
        }
    }
}
