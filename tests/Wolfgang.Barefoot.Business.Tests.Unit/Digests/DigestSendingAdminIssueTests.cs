using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// When every digest of a send fails, the Admins are told, and the issue is put right when one is
/// delivered (DESIGN §12; Barefoot#116).
/// </summary>
public sealed class DigestSendingAdminIssueTests
{
    private static readonly Guid RunId = Guid.Parse("61000000-0000-4000-8000-000000000001");

    private static readonly Guid OtherRunId = Guid.Parse("61000000-0000-4000-8000-000000000002");

    private static readonly Guid Search = Guid.Parse("41000000-0000-4000-8000-000000000001");

    private static readonly Guid Owner = Guid.Parse("41000000-0000-4000-8000-000000000002");

    private static readonly Guid Alex = Guid.Parse("41000000-0000-4000-8000-000000000003");

    private static readonly Guid Robin = Guid.Parse("41000000-0000-4000-8000-000000000004");

    private static readonly DateTimeOffset Now = new(2026, 12, 4, 7, 15, 0, TimeSpan.Zero);

    private readonly InMemoryDeliveryStore _store = new();

    private readonly RecordingSmtpClient _client = new();

    private readonly InMemoryIssueStore _issues = new();

    private readonly DigestSending _sending;



    public DigestSendingAdminIssueTests()
    {
        var runs = new InMemoryRunStore();
        var searches = new InMemoryRunNoticeStore();

        searches.Hold(Search, new SearchOwner(Owner, "Winter week"));
        _issues.HoldAdmins(Alex, Robin);
        _sending = new DigestSending
        (
            _store,
            _client,
            TestClock.At(Now),
            runs,
            new RunEnding(runs, new InMemorySettings(), TestClock.At(Now)),
            new DeliveryIssues(searches, _issues)
        );
    }



    [Fact]
    public async Task SendPendingAsync_when_every_digest_of_the_send_fails_raises_the_issue_for_each_Admin()
    {
        HoldFailing(RunId, "lee@example.com", "sam@example.com");

        await _sending.SendPendingAsync(RunId, CancellationToken.None);

        Assert.Equal([Alex, Robin], _issues.OpenForAdmins.Select(issue => issue.UserId));
        var issue = _issues.OpenForAdmins[0];
        Assert.Equal(IssueKind.AllDeliveriesFailed, issue.Kind);
        Assert.Equal("Every digest of the last send failed: 2 could not be delivered.", issue.Subject);
        Assert.Equal("A digest is delivered.", issue.ResolvesWhen);
        Assert.Null(issue.TargetId);
        Assert.Equal(Now, issue.RaisedUtc);
    }



    [Fact]
    public async Task SendPendingAsync_when_only_one_digest_was_sent_and_it_failed_tells_no_Admin()
    {
        HoldFailing(RunId, "lee@example.com");

        await _sending.SendPendingAsync(RunId, CancellationToken.None);

        Assert.Empty(_issues.OpenForAdmins);
    }



    [Fact]
    public async Task SendPendingAsync_when_one_digest_goes_out_tells_no_Admin_and_puts_an_open_issue_right()
    {
        HoldFailing(RunId, "lee@example.com", "sam@example.com");
        await _sending.SendPendingAsync(RunId, CancellationToken.None);
        HoldFailing(OtherRunId, "lee@example.com");
        _store.Hold(OtherRunId, Delivery("pat@example.com"));

        await _sending.SendPendingAsync(OtherRunId, CancellationToken.None);

        Assert.Empty(_issues.OpenForAdmins);
    }



    [Fact]
    public async Task SendPendingAsync_when_one_digest_goes_out_and_two_fail_tells_no_Admin()
    {
        HoldFailing(RunId, "lee@example.com", "sam@example.com");
        _store.Hold(RunId, Delivery("pat@example.com"));

        await _sending.SendPendingAsync(RunId, CancellationToken.None);

        Assert.Empty(_issues.OpenForAdmins);
    }



    [Fact]
    public async Task SendPendingAsync_when_every_digest_fails_again_raises_no_second_issue()
    {
        HoldFailing(RunId, "lee@example.com", "sam@example.com");
        await _sending.SendPendingAsync(RunId, CancellationToken.None);
        HoldFailing(OtherRunId, "kim@example.com", "jo@example.com");

        await _sending.SendPendingAsync(OtherRunId, CancellationToken.None);

        Assert.Equal(2, _issues.OpenForAdmins.Count);
    }



    private void HoldFailing(Guid runId, params string[] addresses)
    {
        foreach (var address in addresses)
        {
            _client.Refuse(address, "The mail server is down.");
            _store.Hold(runId, Delivery(address));
        }
    }



    private static PendingDelivery Delivery(string address)
    {
        return new PendingDelivery
        {
            Id = Guid.NewGuid(),
            SearchId = Search,
            Address = address,
            Subject = "Winter week",
            HtmlBody = $"<p>{address}</p>",
            TextBody = $"To {address}",
        };
    }
}
