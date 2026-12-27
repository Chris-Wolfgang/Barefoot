using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Mail;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

public sealed class DigestSendingTests
{
    private static readonly Guid RunId = Guid.Parse("60000000-0000-4000-8000-000000000001");

    private static readonly Guid OtherRunId = Guid.Parse("60000000-0000-4000-8000-000000000002");

    private static readonly Guid ToLee = Guid.Parse("70000000-0000-4000-8000-000000000001");

    private static readonly Guid ToSam = Guid.Parse("70000000-0000-4000-8000-000000000002");

    private static readonly Guid ToPat = Guid.Parse("70000000-0000-4000-8000-000000000003");

    private static readonly Guid Search = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid OtherSearch = Guid.Parse("40000000-0000-4000-8000-000000000009");

    private static readonly Guid Owner = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 7, 15, 0, TimeSpan.Zero);

    private readonly InMemoryDeliveryStore _store = new();

    private readonly RecordingSmtpClient _client = new();

    private readonly InMemoryRunStore _runs = new();

    private readonly InMemoryRunNoticeStore _searches = new();

    private readonly InMemoryIssueStore _issues = new();

    private readonly RunEnding _ending;

    private readonly DigestSending _sending;



    public DigestSendingTests()
    {
        _ending = new RunEnding(_runs, new InMemorySettings(), TestClock.At(Now));
        _searches.Hold(Search, new SearchOwner(Owner, "Winter week"));
        _sending = new DigestSending(_store, _client, TestClock.At(Now), _runs, _ending, new DeliveryIssues(_searches, _issues));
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
    public async Task SendPendingAsync_when_a_digest_of_a_search_fails_raises_one_issue_for_its_owner_even_when_another_went_out()
    {
        _store.Hold(RunId, Delivery(ToLee, "lee@example.com"));
        _store.Hold(RunId, Delivery(ToSam, "sam@example.com"));
        _store.Hold(RunId, Delivery(ToPat, "pat@example.com"));
        _client.Refuse("sam@example.com", "The mailbox is full.");
        _client.Refuse("pat@example.com", "The mailbox is full.");

        await _sending.SendPendingAsync(RunId, CancellationToken.None);

        var issue = Assert.Single(_issues.Open);
        Assert.Equal(Owner, issue.UserId);
        Assert.Equal(IssueKind.DeliveryFailed, issue.Kind);
        Assert.Equal(Search, issue.TargetId);
        Assert.Equal(Now, issue.RaisedUtc);
        Assert.Single(_issues.Raised);
    }



    [Fact]
    public async Task SendPendingAsync_when_every_digest_of_a_search_goes_out_puts_its_issue_right_and_leaves_the_others()
    {
        _searches.Hold(OtherSearch, new SearchOwner(Owner, "Summer"));
        _store.Hold(RunId, Delivery(ToLee, "lee@example.com"));
        _store.Hold(RunId, Delivery(ToSam, "sam@example.com") with { SearchId = OtherSearch });
        _client.Refuse("lee@example.com", "The mailbox is full.");
        _client.Refuse("sam@example.com", "The mailbox is full.");
        await _sending.SendPendingAsync(RunId, CancellationToken.None);
        _store.Hold(OtherRunId, Delivery(ToPat, "pat@example.com"));

        await _sending.SendPendingAsync(OtherRunId, CancellationToken.None);

        Assert.Equal(OtherSearch, Assert.Single(_issues.Open).TargetId);
        Assert.Equal(2, _issues.Raised.Count);
    }



    [Fact]
    public async Task SendPendingAsync_when_the_search_of_a_failed_digest_is_gone_raises_nothing()
    {
        _store.Hold(RunId, Delivery(ToLee, "lee@example.com") with { SearchId = OtherSearch });
        _client.Refuse("lee@example.com", "The mailbox is full.");

        var answer = await _sending.SendPendingAsync(RunId, CancellationToken.None);

        Assert.Equal(new DigestSendResponse(SentCount: 0, FailedCount: 1), answer);
        Assert.Empty(_issues.Raised);
    }



    [Fact]
    public async Task SendPendingAsync_when_cancelled_right_after_a_message_went_out_still_records_it_as_sent()
    {
        _store.Hold(RunId, Delivery(ToLee, "lee@example.com"));
        _store.Hold(RunId, Delivery(ToSam, "sam@example.com"));
        using var cancelled = new CancellationTokenSource();
        _client.AfterNextSend = cancelled.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _sending.SendPendingAsync(RunId, cancelled.Token));

        Assert.Equal(DeliveryStatus.Sent, _store.StatusOf(ToLee));
        Assert.Equal(DeliveryStatus.Pending, _store.StatusOf(ToSam));
        Assert.Equal(["lee@example.com"], _client.Sent.Select(mail => mail.ToAddress));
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
    public async Task SendPendingAsync_when_the_run_was_left_in_progress_finishes_it_with_the_outcome_of_its_work()
    {
        var search = Guid.Parse("40000000-0000-4000-8000-000000000001");
        _runs.Hold(new RunState(RunId, RunStatus.InProgress, LatestLeaseExpiresUtc: null, LastClaimUtc: null));
        _runs.SetWork(RunId, new RunWork([search], [], [WorkStatus.Succeeded, WorkStatus.Failed], [new SearchWork(search, WorkStatus.Succeeded), new SearchWork(search, WorkStatus.Failed)]));
        _store.Hold(RunId, Delivery(ToLee, "lee@example.com"));

        var answer = await _sending.SendPendingAsync(RunId, CancellationToken.None);

        var closure = Assert.Single(_runs.Closures);
        Assert.Equal(new DigestSendResponse(SentCount: 1, FailedCount: 0), answer);
        Assert.Equal(RunId, closure.RunId);
        Assert.Equal(RunStatus.Incomplete, closure.Status);
        Assert.Equal(Now, closure.FinishedUtc);
    }



    [Theory]
    [InlineData(RunStatus.Complete)]
    [InlineData(RunStatus.Incomplete)]
    [InlineData(RunStatus.Failed)]
    public async Task SendPendingAsync_when_the_run_is_already_finished_leaves_it_as_it_is(RunStatus status)
    {
        _runs.Hold(new RunState(RunId, status, LatestLeaseExpiresUtc: null, LastClaimUtc: null));
        _store.Hold(RunId, Delivery(ToLee, "lee@example.com"));

        await _sending.SendPendingAsync(RunId, CancellationToken.None);

        Assert.Empty(_runs.Closures);
        Assert.Single(_client.Sent);
    }



    [Fact]
    public async Task SendPendingAsync_when_the_run_is_not_known_sends_what_waits_and_finishes_nothing()
    {
        _store.Hold(RunId, Delivery(ToLee, "lee@example.com"));

        var answer = await _sending.SendPendingAsync(RunId, CancellationToken.None);

        Assert.Equal(1, answer.SentCount);
        Assert.Empty(_runs.Closures);
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        var clock = TestClock.At(Now);
        var issues = new DeliveryIssues(_searches, _issues);

        Assert.Throws<ArgumentNullException>("store", () => new DigestSending(null!, _client, clock, _runs, _ending, issues));
        Assert.Throws<ArgumentNullException>("client", () => new DigestSending(_store, null!, clock, _runs, _ending, issues));
        Assert.Throws<ArgumentNullException>("clock", () => new DigestSending(_store, _client, null!, _runs, _ending, issues));
        Assert.Throws<ArgumentNullException>("runs", () => new DigestSending(_store, _client, clock, null!, _ending, issues));
        Assert.Throws<ArgumentNullException>("ending", () => new DigestSending(_store, _client, clock, _runs, null!, issues));
        Assert.Throws<ArgumentNullException>("issues", () => new DigestSending(_store, _client, clock, _runs, _ending, null!));
        Assert.Throws<ArgumentNullException>("searches", () => new DeliveryIssues(null!, _issues));
        Assert.Throws<ArgumentNullException>("issues", () => new DeliveryIssues(_searches, null!));
    }



    private static PendingDelivery Delivery(Guid id, string address)
    {
        return new PendingDelivery
        {
            Id = id,
            SearchId = Search,
            Address = address,
            Subject = "Winter week",
            HtmlBody = $"<p>{address}</p>",
            TextBody = $"To {address}",
        };
    }
}
