using System.Net;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.Mail;
using Wolfgang.Barefoot.Core.Mail;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Mail;

/// <summary><see cref="SmtpMailClient"/> against <see cref="InProcessSmtpServer"/>, in the clear (Barefoot#111).</summary>
public sealed class SmtpMailClientDeliveryTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 6, 40, 0, TimeSpan.Zero);

    private static readonly OutgoingMail Mail = new("lee@example.com", "Winter week", "<p>Garden room</p>", "Garden room");

    private static readonly IOptions<MailOptions> Sender = Options.Create(new MailOptions { FromAddress = "digests@example.com" });

    private readonly InProcessSmtpServer _server = InProcessSmtpServer.Start();



    public Task InitializeAsync()
    {
        return Task.CompletedTask;
    }



    public async Task DisposeAsync()
    {
        await _server.DisposeAsync();
    }



    [Fact]
    public async Task SendAsync_when_the_server_takes_the_message_answers_sent_and_hands_over_that_message_from_the_sender()
    {
        var outcome = await ClientFor().SendAsync(Mail with { SenderDisplayName = "Barefoot Vacation" }, CancellationToken.None);

        Assert.True(outcome.IsSent);
        var received = Assert.Single(_server.Received);
        Assert.Equal("<digests@example.com>", received.Sender);
        Assert.Equal(["<lee@example.com>"], received.Recipients);
        Assert.Null(received.SignIn);
        Assert.Contains("From: Barefoot Vacation <digests@example.com>\r\n", received.Data, StringComparison.Ordinal);
        Assert.Contains("Subject: Winter week\r\n", received.Data, StringComparison.Ordinal);
        Assert.Contains("multipart/alternative", received.Data, StringComparison.Ordinal);
    }



    [Fact]
    public async Task SendAsync_when_a_user_name_is_set_signs_in_with_it_and_the_password()
    {
        var outcome = await ClientFor("digests@example.com", "secret").SendAsync(Mail, CancellationToken.None);

        Assert.True(outcome.IsSent);
        Assert.Equal("\0digests@example.com\0secret", Assert.Single(_server.Received).SignIn);
    }



    [Fact]
    public async Task SendAsync_when_a_user_name_has_no_password_signs_in_with_an_empty_one()
    {
        await ClientFor("digests@example.com", password: null).SendAsync(Mail, CancellationToken.None);

        Assert.Equal("\0digests@example.com\0", Assert.Single(_server.Received).SignIn);
    }



    [Fact]
    public async Task SendAsync_when_the_server_refuses_the_recipient_answers_failed_with_the_status()
    {
        _server.RecipientRefusal = "550 5.1.1 No such user";

        var outcome = await ClientFor().SendAsync(Mail, CancellationToken.None);

        Assert.Equal("The mail server refused the message: 550 MailboxUnavailable.", outcome.Error);
        Assert.Empty(_server.Received);
    }



    [Fact]
    public async Task SendAsync_when_the_server_refuses_the_sign_in_answers_failed_naming_the_key()
    {
        _server.RefusesSignIn = true;

        var outcome = await ClientFor("digests@example.com", "wrong").SendAsync(Mail, CancellationToken.None);

        Assert.Equal("The mail server refused the sign-in of Smtp:Username.", outcome.Error);
        Assert.Empty(_server.Received);
    }



    [Fact]
    public async Task SendAsync_when_the_connection_drops_after_the_message_is_taken_answers_sent()
    {
        _server.DropsAfterMessage = true;

        var outcome = await ClientFor().SendAsync(Mail, CancellationToken.None);

        Assert.Single(_server.Received);
        Assert.True(outcome.IsSent);
    }



    [Fact]
    public async Task SendAsync_when_the_server_cannot_be_reached_answers_failed_with_the_reason()
    {
        var gone = InProcessSmtpServer.Start();
        var port = gone.Port;
        await gone.DisposeAsync();

        var outcome = await ClientFor(port: port).SendAsync(Mail, CancellationToken.None);

        Assert.StartsWith("The mail server could not be reached: ", outcome.Error, StringComparison.Ordinal);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task SendAsync_when_no_host_is_set_names_its_key(string? host)
    {
        var client = new SmtpMailClient(Options.Create(new SmtpOptions { Host = host }), Sender, TestClock.At(Now));

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => client.SendAsync(Mail, CancellationToken.None));

        Assert.Equal("Smtp:Host is not set, so no mail can be handed over.", thrown.Message);
    }



    private SmtpMailClient ClientFor(string? username = null, string? password = null, int? port = null)
    {
        var options = new SmtpOptions
        {
            Host = IPAddress.Loopback.ToString(),
            Port = port ?? _server.Port,
            TlsMode = SmtpTlsMode.None,
            Username = username,
            Password = password,
        };

        return new SmtpMailClient(Options.Create(options), Sender, TestClock.At(Now));
    }
}
