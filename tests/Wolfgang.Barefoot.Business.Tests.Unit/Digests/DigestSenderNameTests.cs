using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// Every digest sent or resent carries the sender's name of the setting
/// <c>digest.sender_display_name</c> (Barefoot#111).
/// </summary>
public sealed class DigestSenderNameTests
{
    private static readonly Guid RunId = Guid.Parse("60000000-0000-4000-8000-000000000001");

    private static readonly Guid Search = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Owner = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid ToLee = Guid.Parse("70000000-0000-4000-8000-000000000001");

    private static readonly Guid ToSam = Guid.Parse("70000000-0000-4000-8000-000000000002");

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 7, 15, 0, TimeSpan.Zero);

    private readonly InMemoryDeliveryStore _store = new();

    private readonly RecordingSmtpClient _client = new();

    private readonly InMemoryRunStore _runs = new();

    private readonly InMemoryRunNoticeStore _searches = new();

    private readonly InMemorySettings _settings = new();



    public DigestSenderNameTests()
    {
        _searches.Hold(Search, new SearchOwner(Owner, "Winter week"));
    }



    [Fact]
    public async Task SendPendingAsync_when_no_name_is_set_sends_every_digest_under_the_product_name()
    {
        _store.Hold(RunId, Delivery(ToLee, "lee@example.com"));
        _store.Hold(RunId, Delivery(ToSam, "sam@example.com"));

        await Sending().SendPendingAsync(RunId, CancellationToken.None);

        Assert.Equal(["Barefoot Vacation", "Barefoot Vacation"], _client.Sent.Select(mail => mail.SenderDisplayName));
    }



    [Fact]
    public async Task SendPendingAsync_when_a_name_is_set_sends_the_digest_under_it()
    {
        _settings.Set(DigestSettings.SenderDisplayName, "Lee's resort watch");
        _store.Hold(RunId, Delivery(ToLee, "lee@example.com"));

        await Sending().SendPendingAsync(RunId, CancellationToken.None);

        Assert.Equal("Lee's resort watch", Assert.Single(_client.Sent).SenderDisplayName);
    }



    [Fact]
    public async Task SendPendingAsync_when_given_no_settings_sends_the_digest_with_no_name()
    {
        _store.Hold(RunId, Delivery(ToLee, "lee@example.com"));

        var sending = new DigestSending(_store, _client, TestClock.At(Now), _runs, Ending(), Issues());

        await sending.SendPendingAsync(RunId, CancellationToken.None);

        Assert.Null(Assert.Single(_client.Sent).SenderDisplayName);
    }



    [Fact]
    public async Task ResendAsync_when_a_name_is_set_resends_the_digest_under_it()
    {
        _settings.Set(DigestSettings.SenderDisplayName, "Lee's resort watch");
        _store.Hold(RunId, Delivery(ToLee, "lee@example.com"), Owner, Now);

        await Resend(_settings).ResendAsync(ToLee, Visibility.OnlyOf(Owner), CancellationToken.None);

        Assert.Equal("Lee's resort watch", Assert.Single(_client.Sent).SenderDisplayName);
    }



    [Fact]
    public async Task ResendAsync_when_no_name_is_set_resends_the_digest_under_the_product_name()
    {
        _store.Hold(RunId, Delivery(ToLee, "lee@example.com"), Owner, Now);

        await Resend(_settings).ResendAsync(ToLee, Visibility.OnlyOf(Owner), CancellationToken.None);

        Assert.Equal("Barefoot Vacation", Assert.Single(_client.Sent).SenderDisplayName);
    }



    [Fact]
    public async Task ResendAsync_when_given_no_settings_resends_the_digest_with_no_name()
    {
        _store.Hold(RunId, Delivery(ToLee, "lee@example.com"), Owner, Now);

        await Resend(settings: null).ResendAsync(ToLee, Visibility.OnlyOf(Owner), CancellationToken.None);

        Assert.Null(Assert.Single(_client.Sent).SenderDisplayName);
    }



    private DigestSending Sending()
    {
        return new DigestSending(_store, _client, TestClock.At(Now), _runs, Ending(), Issues(), _settings);
    }



    private DigestResend Resend(InMemorySettings? settings)
    {
        return new DigestResend(_store, _client, TestClock.At(Now), Issues(), settings);
    }



    private RunEnding Ending()
    {
        return new RunEnding(_runs, new InMemorySettings(), TestClock.At(Now));
    }



    private DeliveryIssues Issues()
    {
        return new DeliveryIssues(_searches, new InMemoryIssueStore());
    }



    private static PendingDelivery Delivery(Guid id, string address)
    {
        return new PendingDelivery
        {
            Id = id,
            SearchId = Search,
            Address = address,
            Subject = "Winter week",
            HtmlBody = "<p>Garden room</p>",
            TextBody = "Garden room",
        };
    }
}
