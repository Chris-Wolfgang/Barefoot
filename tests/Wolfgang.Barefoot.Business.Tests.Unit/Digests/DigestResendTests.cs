using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Mail;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

public sealed class DigestResendTests
{
    private static readonly Guid RunId = Guid.Parse("60000000-0000-4000-8000-000000000001");

    private static readonly Guid Owner = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Search = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Stranger = Guid.Parse("40000000-0000-4000-8000-000000000003");

    private static readonly Guid ToLee = Guid.Parse("70000000-0000-4000-8000-000000000001");

    private static readonly DateTimeOffset Built = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset Now = new(2026, 11, 5, 9, 0, 0, TimeSpan.Zero);

    private readonly InMemoryDeliveryStore _store = new();

    private readonly RecordingSmtpClient _client = new();

    private readonly InMemoryRunNoticeStore _searches = new();

    private readonly InMemoryIssueStore _issues = new();

    private readonly DigestResend _resend;



    public DigestResendTests()
    {
        _searches.Hold(Search, new SearchOwner(Owner, "Winter week"));
        _resend = new DigestResend(_store, _client, TestClock.At(Now), new DeliveryIssues(_searches, _issues));
        _store.Hold(RunId, Delivery(), Owner, Built);
    }



    [Fact]
    public async Task ResendAsync_when_the_digest_was_sent_mails_the_stored_message_again_and_records_the_attempt()
    {
        await _store.RecordSentAsync(ToLee, Built, CancellationToken.None);

        var answer = await _resend.ResendAsync(ToLee, Visibility.OnlyOf(Owner), CancellationToken.None);

        Assert.Equal
        (
            new OutgoingMail("lee@example.com", "Winter week", "<p>From $4,800.</p>", "From $4,800."),
            Assert.Single(_client.Sent)
        );
        Assert.Equal(DeliveryStatus.Sent, answer.Status);
        Assert.Equal(2, answer.AttemptCount);
        Assert.Equal(Now, answer.SentUtc);
        Assert.Equal(ToLee, answer.Id);
    }



    [Fact]
    public async Task ResendAsync_when_the_digest_had_failed_and_now_goes_out_marks_it_sent()
    {
        await _store.RecordFailedAsync(ToLee, "The mailbox is full.", CancellationToken.None);

        var answer = await _resend.ResendAsync(ToLee, Visibility.EveryOwner, CancellationToken.None);

        Assert.Equal(DeliveryStatus.Sent, answer.Status);
        Assert.Equal(2, answer.AttemptCount);
        Assert.Null(_store.ErrorOf(ToLee));
    }



    [Fact]
    public async Task ResendAsync_when_the_message_is_refused_records_the_error_and_keeps_a_sent_digest_sent()
    {
        await _store.RecordSentAsync(ToLee, Built, CancellationToken.None);
        _client.Refuse("lee@example.com", "The server refused the message.");

        var answer = await _resend.ResendAsync(ToLee, Visibility.OnlyOf(Owner), CancellationToken.None);

        Assert.Equal(DeliveryStatus.Sent, answer.Status);
        Assert.Equal(2, answer.AttemptCount);
        Assert.Equal(Built, answer.SentUtc);
        Assert.Equal("The server refused the message.", _store.ErrorOf(ToLee));
        Assert.Empty(_client.Sent);
    }



    [Fact]
    public async Task ResendAsync_when_the_message_is_refused_raises_an_issue_that_a_later_resend_puts_right()
    {
        _client.Refuse("lee@example.com", "The server refused the message.");
        await _resend.ResendAsync(ToLee, Visibility.OnlyOf(Owner), CancellationToken.None);
        var raised = _issues.Open.ToList();
        var accepting = new DigestResend(_store, new RecordingSmtpClient(), TestClock.At(Now), new DeliveryIssues(_searches, _issues));

        await accepting.ResendAsync(ToLee, Visibility.OnlyOf(Owner), CancellationToken.None);

        var issue = Assert.Single(raised);
        Assert.Equal(Owner, issue.UserId);
        Assert.Equal(Search, issue.TargetId);
        Assert.Empty(_issues.Open);
    }



    [Fact]
    public async Task ResendAsync_when_cancelled_right_after_the_message_went_out_still_records_the_send()
    {
        using var cancelled = new CancellationTokenSource();
        _client.AfterNextSend = cancelled.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _resend.ResendAsync(ToLee, Visibility.OnlyOf(Owner), cancelled.Token));

        Assert.Equal(DeliveryStatus.Sent, _store.StatusOf(ToLee));
        Assert.Equal(1, _store.AttemptCountOf(ToLee));
        Assert.Equal(Now, _store.SentUtcOf(ToLee));
    }



    [Fact]
    public async Task ResendAsync_when_the_caller_may_not_see_the_digest_or_it_does_not_exist_is_refused_as_not_found()
    {
        var hidden = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _resend.ResendAsync(ToLee, Visibility.OnlyOf(Stranger), CancellationToken.None)
        );
        var missing = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _resend.ResendAsync(Stranger, Visibility.EveryOwner, CancellationToken.None)
        );

        Assert.Same(DigestErrors.NotFound, hidden.Code);
        Assert.Same(DigestErrors.NotFound, missing.Code);
        Assert.Empty(_client.Sent);
        Assert.Equal(0, _store.AttemptCountOf(ToLee));
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        var clock = TestClock.At(Now);
        var issues = new DeliveryIssues(_searches, _issues);

        Assert.Throws<ArgumentNullException>("store", () => new DigestResend(null!, _client, clock, issues));
        Assert.Throws<ArgumentNullException>("client", () => new DigestResend(_store, null!, clock, issues));
        Assert.Throws<ArgumentNullException>("clock", () => new DigestResend(_store, _client, null!, issues));
        Assert.Throws<ArgumentNullException>("issues", () => new DigestResend(_store, _client, clock, null!));
    }



    private static PendingDelivery Delivery()
    {
        return new PendingDelivery
        {
            Id = ToLee,
            SearchId = Search,
            Address = "lee@example.com",
            Subject = "Winter week",
            HtmlBody = "<p>From $4,800.</p>",
            TextBody = "From $4,800.",
        };
    }
}
