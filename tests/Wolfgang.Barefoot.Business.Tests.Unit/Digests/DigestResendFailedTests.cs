using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// Retry all failed: every failed digest, over every owner, is mailed again (DESIGN §12,
/// Deliveries; Barefoot#119).
/// </summary>
public sealed class DigestResendFailedTests
{
    private static readonly Guid RunId = Guid.Parse("60000000-0000-4000-8000-000000000001");

    private static readonly Guid Lee = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000003");

    private static readonly Guid LeeSearch = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid KimSearch = Guid.Parse("40000000-0000-4000-8000-000000000004");

    private static readonly DateTimeOffset Built = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset Now = new(2026, 11, 5, 9, 0, 0, TimeSpan.Zero);

    private readonly InMemoryDeliveryStore _store = new();

    private readonly RecordingSmtpClient _client = new();

    private readonly InMemoryRunNoticeStore _searches = new();

    private readonly InMemoryIssueStore _issues = new();

    private readonly DigestResend _resend;



    public DigestResendFailedTests()
    {
        _searches.Hold(LeeSearch, new SearchOwner(Lee, "Winter week"));
        _searches.Hold(KimSearch, new SearchOwner(Kim, "Spring break"));
        _resend = new DigestResend(_store, _client, TestClock.At(Now), new DeliveryIssues(_searches, _issues));
    }



    [Fact]
    public async Task ResendFailedAsync_when_digests_of_several_owners_failed_mails_each_again_oldest_first_and_counts_them()
    {
        var older = Hold(1, LeeSearch, Lee, "lee@example.com", Built);
        var newer = Hold(2, KimSearch, Kim, "kim@example.com", Built.AddHours(1));
        var sent = Hold(3, LeeSearch, Lee, "lee2@example.com", Built);
        var oldest = Hold(4, KimSearch, Kim, "jo@example.com", Built.AddHours(-1));
        await _store.RecordFailedAsync(newer, "The mailbox is full.", CancellationToken.None);
        await _store.RecordFailedAsync(older, "The mailbox is full.", CancellationToken.None);
        await _store.RecordFailedAsync(oldest, "The mailbox is full.", CancellationToken.None);
        await _store.RecordSentAsync(sent, Built, CancellationToken.None);
        _client.Refuse("kim@example.com", "Still full.");

        var counts = await _resend.ResendFailedAsync(CancellationToken.None);

        Assert.Equal(new DigestSendResponse(2, 1), counts);
        Assert.Equal(["jo@example.com", "lee@example.com"], _client.Sent.Select(mail => mail.ToAddress));
        Assert.Equal((DeliveryStatus.Sent, DeliveryStatus.Failed), (_store.StatusOf(older), _store.StatusOf(newer)));
        Assert.Equal("Still full.", _store.ErrorOf(newer));
    }



    [Fact]
    public async Task ResendFailedAsync_when_nothing_failed_mails_nothing_and_counts_zero()
    {
        Hold(1, LeeSearch, Lee, "lee@example.com", Built);

        var counts = await _resend.ResendFailedAsync(CancellationToken.None);

        Assert.Equal(new DigestSendResponse(0, 0), counts);
        Assert.Empty(_client.Sent);
    }



    private Guid Hold(int number, Guid searchId, Guid ownerId, string address, DateTimeOffset createdUtc)
    {
        var id = new Guid(0x70000000, 0, 0x4000, 0x80, 0, 0, 0, 0, 0, 0, (byte)number);
        _store.Hold
        (
            RunId,
            new PendingDelivery
            {
                Id = id,
                SearchId = searchId,
                Address = address,
                Subject = "Digest",
                HtmlBody = "<p>From $4,800.</p>",
                TextBody = "From $4,800.",
            },
            ownerId,
            createdUtc
        );

        return id;
    }
}
