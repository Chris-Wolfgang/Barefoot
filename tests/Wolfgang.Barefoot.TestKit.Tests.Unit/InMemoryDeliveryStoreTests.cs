using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryDeliveryStoreTests
{
    private static readonly Guid RunId = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid OtherRunId = Guid.Parse("5a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid First = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");

    private static readonly Guid Second = Guid.Parse("8c93a4b5-c6d7-4e8f-b90a-1b2c3d4e5f60");

    private static readonly Guid Unknown = Guid.Parse("9d04b5c6-d7e8-4f90-8a1b-2c3d4e5f6071");

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryDeliveryStore _store = new();



    [Fact]
    public async Task ReadPendingAsync_when_digests_are_held_gives_those_of_the_run_oldest_first_then_by_address_then_by_id()
    {
        var owner = Guid.Parse("bf26d7e8-f90a-4b1c-8c3d-4e5f60718293");
        var newest = Delivery(Unknown) with { Address = "alex@example.com" };
        var toSam = Delivery(First) with { Address = "sam@example.com" };
        var toLeeHigherId = Delivery(Second) with { Address = "LEE@example.com" };
        var toLeeLowerId = Delivery(Guid.Parse("1a2b3c4d-5e6f-4a7b-8c9d-0e1f2a3b4c5d"));
        _store.Hold(RunId, newest, owner, Now);
        _store.Hold(RunId, toSam, owner, Now.AddHours(-1));
        _store.Hold(RunId, toLeeHigherId, owner, Now.AddHours(-1));
        _store.Hold(RunId, toLeeLowerId, owner, Now.AddHours(-1));

        var pending = await _store.ReadPendingAsync(RunId, CancellationToken.None);

        Assert.Equal([toLeeLowerId, toLeeHigherId, toSam, newest], pending);
        Assert.Empty(await _store.ReadPendingAsync(OtherRunId, CancellationToken.None));
        Assert.Equal(DeliveryStatus.Pending, _store.StatusOf(First));
        Assert.Equal(0, _store.AttemptCountOf(First));
    }



    [Fact]
    public async Task RecordFailedAsync_when_the_error_is_longer_than_the_store_keeps_cuts_it_off()
    {
        _store.Hold(RunId, Delivery(First));
        _store.Hold(RunId, Delivery(Second));
        var widest = new string('e', InMemoryDeliveryStore.MaxErrorLength);

        await _store.RecordFailedAsync(First, widest + "x", CancellationToken.None);
        await _store.RecordFailedAsync(Second, widest, CancellationToken.None);

        Assert.Equal(2000, InMemoryDeliveryStore.MaxErrorLength);
        Assert.Equal(widest, _store.ErrorOf(First));
        Assert.Equal(widest, _store.ErrorOf(Second));
    }



    [Fact]
    public async Task RecordSentAsync_when_the_digest_is_held_marks_it_sent_and_it_no_longer_waits()
    {
        _store.Hold(RunId, Delivery(First));
        _store.Hold(RunId, Delivery(Second));

        Assert.True(await _store.RecordSentAsync(First, Now, CancellationToken.None));

        Assert.Equal(DeliveryStatus.Sent, _store.StatusOf(First));
        Assert.Equal(1, _store.AttemptCountOf(First));
        Assert.Equal(Now, _store.SentUtcOf(First));
        Assert.Null(_store.ErrorOf(First));
        Assert.Equal(Second, Assert.Single(await _store.ReadPendingAsync(RunId, CancellationToken.None)).Id);
    }



    [Fact]
    public async Task RecordFailedAsync_when_the_digest_waits_marks_it_failed_with_the_error()
    {
        _store.Hold(RunId, Delivery(First));

        Assert.True(await _store.RecordFailedAsync(First, "The mailbox is full.", CancellationToken.None));

        Assert.Equal(DeliveryStatus.Failed, _store.StatusOf(First));
        Assert.Equal(1, _store.AttemptCountOf(First));
        Assert.Equal("The mailbox is full.", _store.ErrorOf(First));
        Assert.Null(_store.SentUtcOf(First));
        Assert.Empty(await _store.ReadPendingAsync(RunId, CancellationToken.None));
    }



    [Fact]
    public async Task RecordFailedAsync_when_the_digest_was_sent_before_keeps_it_sent()
    {
        _store.Hold(RunId, Delivery(First));
        await _store.RecordSentAsync(First, Now, CancellationToken.None);

        await _store.RecordFailedAsync(First, "The server refused the message.", CancellationToken.None);

        Assert.Equal(DeliveryStatus.Sent, _store.StatusOf(First));
        Assert.Equal(2, _store.AttemptCountOf(First));
        Assert.Equal("The server refused the message.", _store.ErrorOf(First));
    }



    [Fact]
    public async Task RecordSentAsync_when_the_digest_failed_before_clears_the_error()
    {
        _store.Hold(RunId, Delivery(First));
        await _store.RecordFailedAsync(First, "The mailbox is full.", CancellationToken.None);

        await _store.RecordSentAsync(First, Now, CancellationToken.None);

        Assert.Equal(DeliveryStatus.Sent, _store.StatusOf(First));
        Assert.Null(_store.ErrorOf(First));
        Assert.Equal(2, _store.AttemptCountOf(First));
    }



    [Fact]
    public async Task RecordSentAsync_when_there_is_no_such_delivery_says_so()
    {
        Assert.False(await _store.RecordSentAsync(Unknown, Now, CancellationToken.None));
        Assert.False(await _store.RecordFailedAsync(Unknown, "The mailbox is full.", CancellationToken.None));
        Assert.Throws<InvalidOperationException>(() => _store.StatusOf(Unknown));
    }



    [Fact]
    public async Task ReadAsync_when_the_caller_may_see_the_owner_gives_the_delivery_as_it_stands()
    {
        var owner = Guid.Parse("bf26d7e8-f90a-4b1c-8c3d-4e5f60718293");
        _store.Hold(RunId, Delivery(First), owner, Now.AddHours(-1));
        await _store.RecordSentAsync(First, Now, CancellationToken.None);

        var stored = await _store.ReadAsync(First, Visibility.OnlyOf(owner), CancellationToken.None);

        Assert.NotNull(stored);
        Assert.Equal
        (
            new DigestDeliveryResponse
            (
                First,
                Guid.Parse("ae15c6d7-e8f9-4a0b-9b2c-3d4e5f607182"),
                RunId,
                "lee@example.com",
                "Winter week: 3 matches from $4,800",
                DeliveryStatus.Sent,
                AttemptCount: 1,
                Now.AddHours(-1),
                Now
            ),
            stored.Delivery
        );
        Assert.Equal("<p>From $4,800.</p>", stored.HtmlBody);
        Assert.Equal("From $4,800.", stored.TextBody);
    }



    [Fact]
    public async Task ReadAsync_when_the_caller_may_not_see_the_owner_or_nothing_is_held_gives_nothing()
    {
        var owner = Guid.Parse("bf26d7e8-f90a-4b1c-8c3d-4e5f60718293");
        _store.Hold(RunId, Delivery(First), owner, Now);
        _store.Hold(RunId, Delivery(Second));

        Assert.Null(await _store.ReadAsync(First, Visibility.OnlyOf(Unknown), CancellationToken.None));
        Assert.Null(await _store.ReadAsync(Unknown, Visibility.EveryOwner, CancellationToken.None));
        Assert.NotNull(await _store.ReadAsync(First, Visibility.EveryOwner, CancellationToken.None));
        Assert.Equal(DateTimeOffset.UnixEpoch, (await _store.ReadAsync(Second, Visibility.EveryOwner, CancellationToken.None))!.Delivery.CreatedUtc);
    }



    [Fact]
    public async Task RecordFailedAsync_when_an_argument_is_wrong_or_a_call_is_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        Assert.Throws<ArgumentNullException>("delivery", () => _store.Hold(RunId, null!));
        await Assert.ThrowsAsync<ArgumentException>("error", () => _store.RecordFailedAsync(First, " ", CancellationToken.None));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadPendingAsync(RunId, cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadAsync(First, Visibility.EveryOwner, cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.RecordSentAsync(First, Now, cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.RecordFailedAsync(First, "The mailbox is full.", cancelled.Token));
    }



    private static PendingDelivery Delivery(Guid id)
    {
        return new PendingDelivery
        {
            Id = id,
            SearchId = Guid.Parse("ae15c6d7-e8f9-4a0b-9b2c-3d4e5f607182"),
            Address = "lee@example.com",
            Subject = "Winter week: 3 matches from $4,800",
            HtmlBody = "<p>From $4,800.</p>",
            TextBody = "From $4,800.",
        };
    }
}
