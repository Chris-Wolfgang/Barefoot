using System.Net;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.Mail;
using Wolfgang.Barefoot.Core.Mail;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Mail;

/// <summary>
/// <see cref="SmtpMailClient"/> against a mail server that cannot take the message in ways MailKit reports
/// with exceptions other than a refused command: each is a failed outcome, not an exception (Barefoot#881).
/// </summary>
public sealed class SmtpMailClientFailureTests : IAsyncLifetime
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
    public async Task SendAsync_when_the_server_offers_no_starttls_answers_failed_with_the_reason()
    {
        var outcome = await ClientFor(SmtpTlsMode.StartTls).SendAsync(Mail, CancellationToken.None);

        Assert.Equal
        (
            "The mail server could not take the message: NotSupportedException: The SMTP server does not support the STARTTLS extension.",
            outcome.Error
        );
        Assert.Empty(_server.Received);
    }



    [Fact]
    public async Task SendAsync_when_the_server_offers_no_sign_in_answers_failed_with_the_reason()
    {
        _server.OffersNoSignIn = true;

        var outcome = await ClientFor(SmtpTlsMode.None, "digests@example.com").SendAsync(Mail, CancellationToken.None);

        Assert.Equal
        (
            "The mail server could not take the message: NotSupportedException: The SMTP server does not support authentication.",
            outcome.Error
        );
        Assert.Empty(_server.Received);
    }



    [Fact]
    public async Task SendAsync_when_the_server_wants_a_sign_in_for_the_sender_answers_failed_with_the_reason()
    {
        _server.SenderRefusal = "530 5.7.0 Authentication required";

        var outcome = await ClientFor(SmtpTlsMode.None).SendAsync(Mail, CancellationToken.None);

        Assert.Equal
        (
            "The mail server could not take the message: SmtpServiceNotAuthenticatedException: 5.7.0 Authentication required",
            outcome.Error
        );
        Assert.Empty(_server.Received);
    }



    [Fact]
    public async Task SendAsync_when_the_call_is_cancelled_throws_rather_than_answering_failed()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ClientFor(SmtpTlsMode.None).SendAsync(Mail, cancellation.Token));
    }



    private SmtpMailClient ClientFor(SmtpTlsMode tlsMode, string? username = null)
    {
        var options = new SmtpOptions
        {
            Host = IPAddress.Loopback.ToString(),
            Port = _server.Port,
            TlsMode = tlsMode,
            Username = username,
            Password = username is null ? null : "secret",
        };

        return new SmtpMailClient(Options.Create(options), Sender, TestClock.At(Now));
    }
}
