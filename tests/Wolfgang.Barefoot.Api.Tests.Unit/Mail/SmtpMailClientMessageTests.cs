using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using Wolfgang.Barefoot.Api.Mail;
using Wolfgang.Barefoot.Core.Mail;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Mail;

/// <summary>The message <see cref="SmtpMailClient"/> builds from an <see cref="OutgoingMail"/> (Barefoot#111).</summary>
public sealed class SmtpMailClientMessageTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 6, 40, 0, TimeSpan.Zero);

    private static readonly OutgoingMail Mail = new("lee@example.com", "Winter week · from $4,800", "<p>Garden room</p>", "Garden room — 7 nights");



    [Fact]
    public void Message_when_given_a_mail_addresses_it_to_the_one_recipient_with_its_subject_and_date()
    {
        var message = SmtpMailClient.Message(Mail, Now)!;

        var to = Assert.IsType<MailboxAddress>(Assert.Single(message.To));
        Assert.Equal("lee@example.com", to.Address);
        Assert.Empty(message.Cc);
        Assert.Empty(message.Bcc);
        Assert.Equal("Winter week · from $4,800", message.Subject);
        Assert.Equal(Now, message.Date);
    }



    [Fact]
    public void Message_when_given_a_mail_holds_the_text_part_then_the_html_part_as_alternatives()
    {
        var message = SmtpMailClient.Message(Mail, Now)!;

        var body = Assert.IsType<MultipartAlternative>(message.Body);
        Assert.Equal(2, body.Count);
        Assert.Equal("text/plain", body[0].ContentType.MimeType);
        Assert.Equal("text/html", body[1].ContentType.MimeType);
        Assert.Equal("Garden room — 7 nights", message.TextBody);
        Assert.Equal("<p>Garden room</p>", message.HtmlBody);
    }



    [Theory]
    [InlineData("")]
    [InlineData("lee@example.com, sam@example.com")]
    public void Message_when_the_address_is_not_one_mailbox_is_null(string address)
    {
        Assert.Null(SmtpMailClient.Message(Mail with { ToAddress = address }, Now));
    }



    [Fact]
    public async Task SendAsync_when_the_address_is_not_one_mailbox_answers_failed_without_reaching_a_server()
    {
        var client = new SmtpMailClient(Options.Create(new SmtpOptions()), TestClock.At(Now));

        var outcome = await client.SendAsync(Mail with { ToAddress = "lee@example.com, sam@example.com" }, CancellationToken.None);

        Assert.Equal("The address is not one e-mail address a mail server can take.", outcome.Error);
    }



    [Theory]
    [InlineData("StartTls", SecureSocketOptions.StartTls)]
    [InlineData("SslOnConnect", SecureSocketOptions.SslOnConnect)]
    [InlineData("None", SecureSocketOptions.None)]
    public void SocketOptions_when_given_a_mode_answers_the_mailkit_option(string mode, SecureSocketOptions expected)
    {
        Assert.Equal(expected, SmtpMailClient.SocketOptions(Enum.Parse<SmtpTlsMode>(mode)));
    }



    [Fact]
    public void SmtpMailClient_when_given_no_options_or_no_clock_throws()
    {
        Assert.Throws<ArgumentNullException>("options", () => new SmtpMailClient(null!, TestClock.At(Now)));
        Assert.Throws<ArgumentNullException>("clock", () => new SmtpMailClient(Options.Create(new SmtpOptions()), null!));
    }



    [Fact]
    public async Task SendAsync_when_given_no_mail_throws()
    {
        var client = new SmtpMailClient(Options.Create(new SmtpOptions()), TestClock.At(Now));

        await Assert.ThrowsAsync<ArgumentNullException>("mail", () => client.SendAsync(null!, CancellationToken.None));
    }
}
