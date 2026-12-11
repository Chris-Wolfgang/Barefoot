using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryDeliveryStoreFilterTests
{
    private static readonly Guid Lee = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000003");

    private static readonly Guid RunId = Guid.Parse("60000000-0000-4000-8000-000000000001");

    private static readonly Guid OtherRunId = Guid.Parse("60000000-0000-4000-8000-000000000002");

    private static readonly DateTimeOffset Built = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryDeliveryStore _store = new();



    [Theory]
    [MemberData(nameof(Filters))]
    public async Task ListAsync_when_narrowed_by_status_run_owner_or_address_keeps_only_those_digests(DigestFilter filter, int[] expected)
    {
        await SeedAsync();
        Assert.True(DigestLists.TryResolve(new PageRequest(), out var query));

        var page = await _store.ListAsync(Visibility.EveryOwner, filter, query!, CancellationToken.None);

        Assert.Equal
        (
            expected.Select(Id).Order(),
            page.Items.Select(item => item.Id).Order()
        );
    }



    public static TheoryData<DigestFilter, int[]> Filters => new()
    {
        { new DigestFilter(Status: DeliveryStatus.Failed), [1, 2] },
        { new DigestFilter(Status: DeliveryStatus.Sent), [3] },
        { new DigestFilter(RunId: OtherRunId), [4] },
        { new DigestFilter(OwnerId: Kim), [2, 4] },
        { new DigestFilter(Address: " KIM@example.com "), [2] },
        { new DigestFilter(Address: "  "), [1, 2, 3, 4, 5] },
    };



    private async Task SeedAsync()
    {
        Hold(1, RunId, Lee, "lee@example.com");
        Hold(2, RunId, Kim, "kim@example.com");
        Hold(3, RunId, Lee, "lee@example.com");
        Hold(4, OtherRunId, Kim, "pat@example.com");
        Hold(5, RunId, Lee, "sam@example.com");
        await _store.RecordFailedAsync(Id(1), "The mailbox is full.", CancellationToken.None);
        await _store.RecordFailedAsync(Id(2), "The mailbox is full.", CancellationToken.None);
        await _store.RecordSentAsync(Id(3), Built, CancellationToken.None);
    }



    private void Hold(int number, Guid runId, Guid ownerId, string address)
    {
        _store.Hold
        (
            runId,
            new PendingDelivery
            {
                Id = Id(number),
                SearchId = Guid.NewGuid(),
                Address = address,
                Subject = "Digest",
                HtmlBody = "<p>Hi.</p>",
                TextBody = "Hi.",
            },
            ownerId,
            Built
        );
    }



    private static Guid Id(int number)
    {
        return new Guid(0x70000000, 0, 0x4000, 0x80, 0, 0, 0, 0, 0, 0, (byte)number);
    }
}
