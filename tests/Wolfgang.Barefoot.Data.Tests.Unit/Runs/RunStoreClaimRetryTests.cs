using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// A worker that loses the race for a row claims again, up to three tries in all, and only then
/// gets the database's exception (ADR 0003). On SQLite.
/// </summary>
public sealed class RunStoreClaimRetryTests
{
    [Fact]
    public async Task ClaimAsync_when_the_first_two_tries_lose_the_race_gives_what_the_third_claims()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();
        var tries = 0;

        var claimed = await new RunStore(context).ClaimAsync
        (
            () =>
            {
                tries++;

                return tries < 3
                    ? throw new DbUpdateConcurrencyException("Another worker took the row.")
                    : Task.FromResult<string?>("claimed");
            }
        );

        Assert.Equal("claimed", claimed);
        Assert.Equal(3, tries);
    }



    [Fact]
    public async Task ClaimAsync_when_every_try_loses_the_race_stops_after_the_third()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();
        var tries = 0;

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>
        (
            () => new RunStore(context).ClaimAsync<string>
            (
                () =>
                {
                    tries++;

                    throw new DbUpdateConcurrencyException("Another worker took the row.");
                }
            )
        );

        Assert.Equal(3, tries);
    }



    [Fact]
    public async Task ClaimAsync_when_a_try_loses_the_race_forgets_what_it_read()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();
        var tracked = new List<int>();

        await new RunStore(context).ClaimAsync
        (
            () =>
            {
                tracked.Add(context.ChangeTracker.Entries().Count());

                if (tracked.Count == 1)
                {
                    context.AppUsers.Attach(new() { Oid = Guid.NewGuid(), DisplayName = "Lee", Email = "lee@example.com", LastSeenUtc = DateTimeOffset.UnixEpoch });

                    throw new DbUpdateConcurrencyException("Another worker took the row.");
                }

                return Task.FromResult<string?>("claimed");
            }
        );

        Assert.Equal([0, 0], tracked);
    }
}
