using Wolfgang.Barefoot.Core.Mail;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class RecordingSmtpClientTests
{
    private readonly RecordingSmtpClient _client = new();



    [Fact]
    public async Task SendAsync_when_the_address_is_not_refused_accepts_the_message_and_keeps_it()
    {
        var mail = Mail("lee@example.com");

        var outcome = await _client.SendAsync(mail, CancellationToken.None);

        Assert.True(outcome.IsSent);
        Assert.Same(mail, Assert.Single(_client.Sent));
    }



    [Fact]
    public async Task AfterNextSend_when_set_runs_once_after_the_next_message_that_goes_out()
    {
        var runs = 0;
        _client.Refuse("sam@example.com", "The mailbox is full.");
        _client.AfterNextSend = () => runs += _client.Sent.Count;

        await _client.SendAsync(Mail("sam@example.com"), CancellationToken.None);
        await _client.SendAsync(Mail("lee@example.com"), CancellationToken.None);
        await _client.SendAsync(Mail("lee@example.com"), CancellationToken.None);

        Assert.Equal(1, runs);
        Assert.Null(_client.AfterNextSend);
    }



    [Fact]
    public async Task SendAsync_when_the_address_is_refused_fails_with_the_error_and_keeps_nothing()
    {
        _client.Refuse("lee@example.com", "The mailbox is full.");

        var outcome = await _client.SendAsync(Mail("LEE@example.com"), CancellationToken.None);
        var other = await _client.SendAsync(Mail("sam@example.com"), CancellationToken.None);

        Assert.False(outcome.IsSent);
        Assert.Equal("The mailbox is full.", outcome.Error);
        Assert.True(other.IsSent);
        Assert.Equal("sam@example.com", Assert.Single(_client.Sent).ToAddress);
    }



    [Fact]
    public async Task SendAsync_when_the_message_is_missing_or_the_call_is_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<ArgumentNullException>("mail", () => _client.SendAsync(null!, CancellationToken.None));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _client.SendAsync(Mail("lee@example.com"), cancelled.Token));
    }



    [Fact]
    public void Refuse_when_the_address_or_the_error_is_blank_throws()
    {
        Assert.Throws<ArgumentException>("address", () => _client.Refuse(" ", "The mailbox is full."));
        Assert.Throws<ArgumentException>("error", () => _client.Refuse("lee@example.com", " "));
    }



    private static OutgoingMail Mail(string address)
    {
        return new OutgoingMail(address, "Winter week: 3 matches from $4,800", "<p>From $4,800.</p>", "From $4,800.");
    }
}
