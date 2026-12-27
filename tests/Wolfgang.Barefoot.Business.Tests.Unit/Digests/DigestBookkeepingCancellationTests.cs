using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// The issues that follow a send are raised and put right even when the call is cancelled after a
/// message went out: a repeat finds nothing waiting, so it could not make them up (Barefoot#892).
/// </summary>
public sealed class DigestBookkeepingCancellationTests
{
    private static readonly Guid RunId = Guid.Parse("62000000-0000-4000-8000-000000000001");

    private static readonly Guid OtherRunId = Guid.Parse("62000000-0000-4000-8000-000000000002");

    private static readonly Guid ToAmy = Guid.Parse("72000000-0000-4000-8000-000000000001");

    private static readonly Guid ToLee = Guid.Parse("72000000-0000-4000-8000-000000000002");

    private static readonly Guid ToSam = Guid.Parse("72000000-0000-4000-8000-000000000003");

    private static readonly Guid ToPat = Guid.Parse("72000000-0000-4000-8000-000000000004");

    private static readonly Guid Search = Guid.Parse("42000000-0000-4000-8000-000000000001");

    private static readonly Guid OtherSearch = Guid.Parse("42000000-0000-4000-8000-000000000002");

    private static readonly Guid Owner = Guid.Parse("42000000-0000-4000-8000-000000000003");

    private static readonly Guid Alex = Guid.Parse("42000000-0000-4000-8000-000000000004");

    private static readonly DateTimeOffset Now = new(2026, 12, 22, 7, 15, 0, TimeSpan.Zero);

    private readonly InMemoryDeliveryStore _store = new();

    private readonly RecordingSmtpClient _client = new();

    private readonly InMemoryRunNoticeStore _searches = new();

    private readonly InMemoryIssueStore _issues = new();

    private readonly DigestSending _sending;



    public DigestBookkeepingCancellationTests()
    {
        var runs = new InMemoryRunStore();

        _searches.Hold(Search, new SearchOwner(Owner, "Winter week"));
        _searches.Hold(OtherSearch, new SearchOwner(Owner, "Summer"));
        _issues.HoldAdmins(Alex);
        _sending = new DigestSending
        (
            _store,
            _client,
            TestClock.At(Now),
            runs,
            new RunEnding(runs, new InMemorySettings(), TestClock.At(Now)),
            new DeliveryIssues(_searches, _issues)
        );
    }



    [Fact]
    public async Task SendPendingAsync_when_cancelled_after_the_last_message_still_raises_the_issue_of_a_failed_digest()
    {
        _store.Hold(RunId, Delivery(ToAmy, "amy@example.com", Search));
        _store.Hold(RunId, Delivery(ToLee, "lee@example.com", OtherSearch));
        _client.Refuse("amy@example.com", "The mailbox is full.");
        using var cancelled = new CancellationTokenSource();
        _client.AfterNextSend = cancelled.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _sending.SendPendingAsync(RunId, cancelled.Token));

        var issue = Assert.Single(_issues.Open);
        Assert.Equal(IssueKind.DeliveryFailed, issue.Kind);
        Assert.Equal(Search, issue.TargetId);
        Assert.Equal(DeliveryStatus.Failed, _store.StatusOf(ToAmy));
        Assert.Equal(DeliveryStatus.Sent, _store.StatusOf(ToLee));
    }



    [Fact]
    public async Task SendPendingAsync_when_cancelled_between_messages_raises_the_issue_of_a_digest_that_failed_before()
    {
        _store.Hold(RunId, Delivery(ToAmy, "amy@example.com", Search));
        _store.Hold(RunId, Delivery(ToLee, "lee@example.com", OtherSearch));
        _store.Hold(RunId, Delivery(ToSam, "sam@example.com", OtherSearch));
        _client.Refuse("amy@example.com", "The mailbox is full.");
        using var cancelled = new CancellationTokenSource();
        _client.AfterNextSend = cancelled.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _sending.SendPendingAsync(RunId, cancelled.Token));

        Assert.Equal(Search, Assert.Single(_issues.Open).TargetId);
        Assert.Equal(DeliveryStatus.Pending, _store.StatusOf(ToSam));
    }



    [Fact]
    public async Task SendPendingAsync_when_cancelled_after_a_message_went_out_still_puts_the_issues_right()
    {
        _store.Hold(OtherRunId, Delivery(ToAmy, "amy@example.com", Search));
        _store.Hold(OtherRunId, Delivery(ToSam, "sam@example.com", Search));
        _client.Refuse("amy@example.com", "The mailbox is full.");
        _client.Refuse("sam@example.com", "The mailbox is full.");
        await _sending.SendPendingAsync(OtherRunId, CancellationToken.None);
        _store.Hold(RunId, Delivery(ToPat, "pat@example.com", Search));
        using var cancelled = new CancellationTokenSource();
        _client.AfterNextSend = cancelled.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _sending.SendPendingAsync(RunId, cancelled.Token));

        Assert.Empty(_issues.Open);
        Assert.Empty(_issues.OpenForAdmins);
    }



    [Fact]
    public async Task ResendAsync_when_cancelled_after_the_message_went_out_still_puts_the_issue_right()
    {
        _store.Hold(RunId, Delivery(ToLee, "lee@example.com", Search), Owner, Now);
        var refusing = new RecordingSmtpClient();
        refusing.Refuse("lee@example.com", "The mailbox is full.");
        await Resend(refusing).ResendAsync(ToLee, Visibility.EveryOwner, CancellationToken.None);
        using var cancelled = new CancellationTokenSource();
        _client.AfterNextSend = cancelled.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Resend(_client).ResendAsync(ToLee, Visibility.EveryOwner, cancelled.Token));

        Assert.Empty(_issues.Open);
        Assert.Equal(DeliveryStatus.Sent, _store.StatusOf(ToLee));
    }



    private DigestResend Resend(RecordingSmtpClient client)
    {
        return new DigestResend(_store, client, TestClock.At(Now), new DeliveryIssues(_searches, _issues));
    }



    private static PendingDelivery Delivery(Guid id, string address, Guid searchId)
    {
        return new PendingDelivery
        {
            Id = id,
            SearchId = searchId,
            Address = address,
            Subject = "Winter week",
            HtmlBody = $"<p>{address}</p>",
            TextBody = $"To {address}",
        };
    }
}
