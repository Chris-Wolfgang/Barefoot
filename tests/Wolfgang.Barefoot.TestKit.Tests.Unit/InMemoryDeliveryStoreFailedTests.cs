using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryDeliveryStoreFailedTests
{
    private static readonly Guid RunId = Guid.Parse("60000000-0000-4000-8000-000000000001");

    private static readonly DateTimeOffset Built = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryDeliveryStore _store = new();



    [Fact]
    public async Task ReadFailedAsync_when_digests_failed_lists_only_those_oldest_first_then_by_id()
    {
        var newer = Hold(1, Built.AddHours(1));
        var olderHigh = Hold(3, Built);
        var olderLow = Hold(2, Built);
        var sent = Hold(4, Built);
        Hold(5, Built);
        foreach (var id in new[] { newer, olderHigh, olderLow })
        {
            await _store.RecordFailedAsync(id, "The mailbox is full.", CancellationToken.None);
        }

        await _store.RecordSentAsync(sent, Built, CancellationToken.None);

        Assert.Equal([olderLow, olderHigh, newer], await _store.ReadFailedAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ReadFailedAsync_when_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _store.ReadFailedAsync(cancelled.Token));
    }



    private Guid Hold(int number, DateTimeOffset createdUtc)
    {
        var id = new Guid(0x70000000, 0, 0x4000, 0x80, 0, 0, 0, 0, 0, 0, (byte)number);
        _store.Hold
        (
            RunId,
            new PendingDelivery
            {
                Id = id,
                SearchId = Guid.Parse("40000000-0000-4000-8000-000000000001"),
                Address = "lee@example.com",
                Subject = "Digest",
                HtmlBody = "<p>Hi.</p>",
                TextBody = "Hi.",
            },
            Guid.Parse("40000000-0000-4000-8000-000000000002"),
            createdUtc
        );

        return id;
    }
}
