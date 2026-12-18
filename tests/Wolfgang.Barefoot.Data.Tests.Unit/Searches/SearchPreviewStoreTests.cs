using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Data.Searches;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Searches;

/// <summary>
/// The search preview reads the resorts a definition names, online as a run reads it (Barefoot#69).
/// On SQLite.
/// </summary>
public sealed class SearchPreviewStoreTests
{
    private static readonly Guid Gateway = Id(5);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);



    [Fact]
    public async Task ReadResortsAsync_when_resorts_are_named_gives_those_that_exist_online_by_their_open_span()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var resorts = await new SearchPreviewStore(context).ReadResortsAsync([Id(11), Id(12), Id(13), Id(99)], CancellationToken.None);

        Assert.Equal
        (
            [
                new PreviewResort(Id(11), "Example Bay Resort", "Bay", Gateway, IsOnline: true),
                new PreviewResort(Id(12), "Example Cove Resort", ShortName: null, Gateway, IsOnline: false),
                new PreviewResort(Id(13), "Example Dune Resort", ShortName: null, GatewayAirportId: null, IsOnline: false),
            ],
            resorts.OrderBy(resort => resort.ResortId)
        );
    }



    [Fact]
    public async Task ReadResortsAsync_when_given_no_ids_throws()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<ArgumentNullException>("resortIds", () => new SearchPreviewStore(context).ReadResortsAsync(null!, CancellationToken.None));
    }



    [Fact]
    public void Constructor_when_given_no_context_throws()
    {
        Assert.Throws<ArgumentNullException>("context", () => new SearchPreviewStore(null!));
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.Airports.Add
        (
            new Airport
            {
                Id = Gateway,
                Code = "GGG",
                Name = "Example International",
                City = "Example City",
                Country = "Exampleland",
                IsGateway = true,
                FirstSeenUtc = Now,
            }
        );
        seed.Resorts.AddRange
        (
            Resort(11, "RES1", "Example Bay Resort", "Bay", Gateway),
            Resort(12, "RES2", "Example Cove Resort", shortName: null, Gateway),
            Resort(13, "RES3", "Example Dune Resort", shortName: null, gatewayId: null),
            Resort(14, "RES4", "Example Point Resort", shortName: null, Gateway)
        );

        // Bay is online now; Cove was and went offline; Dune has no span at all.
        seed.ResortSpans.AddRange
        (
            Span(20, 11, ResortSpan.OpenStart, ResortSpan.OpenEnd, ResortSpanStatus.Online),
            Span(21, 12, ResortSpan.OpenStart, new DateOnly(2026, 10, 19), ResortSpanStatus.Online),
            Span(22, 12, new DateOnly(2026, 10, 20), ResortSpan.OpenEnd, ResortSpanStatus.Offline),
            Span(23, 14, ResortSpan.OpenStart, ResortSpan.OpenEnd, ResortSpanStatus.Online)
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static Resort Resort(int id, string code, string name, string? shortName, Guid? gatewayId)
    {
        return new Resort
        {
            Id = Id(id),
            Code = code,
            Name = name,
            ShortName = shortName,
            Brand = Brand.Sandals,
            Island = "North Island",
            GatewayAirportId = gatewayId,
            FirstSeenUtc = Now,
        };
    }



    private static ResortSpan Span(int id, int resortId, DateOnly from, DateOnly to, ResortSpanStatus status)
    {
        return new ResortSpan
        {
            Id = Id(id),
            ResortId = Id(resortId),
            EffDate = from,
            EndDate = to,
            Status = status,
        };
    }



    private static Guid Id(int value)
    {
        return new Guid(value, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
