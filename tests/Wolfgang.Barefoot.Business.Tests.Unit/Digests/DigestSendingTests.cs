using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Mail;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

public sealed class DigestSendingTests
{
    private static readonly Guid RunId = Guid.Parse("60000000-0000-4000-8000-000000000001");

    private static readonly Guid OtherRunId = Guid.Parse("60000000-0000-4000-8000-000000000002");

    private static readonly Guid ToLee = Guid.Parse("70000000-0000-4000-8000-000000000001");

    private static readonly Guid ToSam = Guid.Parse("70000000-0000-4000-8000-000000000002");

    private static readonly Guid ToPat = Guid.Parse("70000000-0000-4000-8000-000000000003");

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 7, 15, 0, TimeSpan.Zero);

    private readonly InMemoryDeliveryStore _store = new();

    private readonly RecordingSmtpClient _client = new();

    private readonly DigestSending _sending;



    public DigestSendingTests()
    {
        _sending = new DigestSending(_store, _client, TestClock.At(Now));
    }



    [Fact]
    public async Task SendPendingAsync_when_digests_wait_mails_each_as_stored_and_marks_it_sent()
    {
        _store.Hold(RunId, Delivery(ToLee, "lee@example.com"));
        _store.Hold(RunId, Delivery(ToSam, "sam@example.com"));

        var answer = await _sending.SendPendingAsync(RunId, CancellationToken.None);

        Assert.Equal(new DigestSendResponse(SentCount: 2, FailedCount: 0), answer);
        Assert.Equal
        (
            [
                new OutgoingMail("lee@example.com", "Winter week", "<p>lee@example.com</p>", "To lee@example.com"),
                new OutgoingMail("sam@example.com", "Winter week", "<p>sam@example.com</p>", "To sam@example.com"),
            ],
            _client.Sent
        );
        Assert.Equal(DeliveryStatus.Sent, _store.StatusOf(ToLee));
        Assert.Equal(Now, _store.SentUtcOf(ToLee));
        Assert.Equal(DeliveryStatus.Sent, _store.StatusOf(ToSam));
    }



    [Fact]
    public async Task SendPendingAsync_when_one_message_is_refused_records_the_error_and_sends_the_others()
    {
        _store.Hold(RunId, Delivery(ToLee, "lee@example.com"));
        _store.Hold(RunId, Delivery(ToSam, "sam@example.com"));
        _store.Hold(RunId, Delivery(ToPat, "pat@example.com"));
        _client.Refuse("sam@example.com", "The mailbox is full.");

        var answer = await _sending.SendPendingAsync(RunId, CancellationToken.None);

        Assert.Equal(new DigestSendResponse(SentCount: 2, FailedCount: 1), answer);
        Assert.Equal(DeliveryStatus.Failed, _store.StatusOf(ToSam));
        Assert.Equal("The mailbox is full.", _store.ErrorOf(ToSam));
        Assert.Null(_store.SentUtcOf(ToSam));
        Assert.Equal(["lee@example.com", "pat@example.com"], _client.Sent.Select(mail => mail.ToAddress));
    }



    [Fact]
    public async Task SendPendingAsync_when_repeated_finds_nothing_waiting_and_mails_nothing_more()
    {
        _store.Hold(RunId, Delivery(ToLee, "lee@example.com"));
        _store.Hold(RunId, Delivery(ToSam, "sam@example.com"));
        _client.Refuse("sam@example.com", "The mailbox is full.");
        await _sending.SendPendingAsync(RunId, CancellationToken.None);

        var again = await _sending.SendPendingAsync(RunId, CancellationToken.None);

        Assert.Equal(new DigestSendResponse(SentCount: 0, FailedCount: 0), again);
        Assert.Single(_client.Sent);
        Assert.Equal(1, _store.AttemptCountOf(ToLee));
        Assert.Equal(1, _store.AttemptCountOf(ToSam));
    }



    [Fact]
    public async Task SendPendingAsync_when_another_run_has_digests_waiting_leaves_them()
    {
        _store.Hold(OtherRunId, Delivery(ToLee, "lee@example.com"));

        var answer = await _sending.SendPendingAsync(RunId, CancellationToken.None);

        Assert.Equal(new DigestSendResponse(SentCount: 0, FailedCount: 0), answer);
        Assert.Empty(_client.Sent);
        Assert.Equal(DeliveryStatus.Pending, _store.StatusOf(ToLee));
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        var clock = TestClock.At(Now);

        Assert.Throws<ArgumentNullException>("store", () => new DigestSending(null!, _client, clock));
        Assert.Throws<ArgumentNullException>("client", () => new DigestSending(_store, null!, clock));
        Assert.Throws<ArgumentNullException>("clock", () => new DigestSending(_store, _client, null!));
    }



    private static PendingDelivery Delivery(Guid id, string address)
    {
        return new PendingDelivery
        {
            Id = id,
            SearchId = Guid.Parse("40000000-0000-4000-8000-000000000001"),
            Address = address,
            Subject = "Winter week",
            HtmlBody = $"<p>{address}</p>",
            TextBody = $"To {address}",
        };
    }
}
