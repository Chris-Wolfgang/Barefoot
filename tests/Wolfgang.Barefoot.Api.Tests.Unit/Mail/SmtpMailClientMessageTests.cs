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

    private const string From = "digests@example.com";

    private static readonly OutgoingMail Mail = new("lee@example.com", "Winter week · from $4,800", "<p>Garden room</p>", "Garden room — 7 nights");



    [Fact]
    public void Message_when_given_a_mail_addresses_it_to_the_one_recipient_with_its_subject_and_date()
    {
        var message = SmtpMailClient.Message(Mail, Now, From)!;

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
        var message = SmtpMailClient.Message(Mail, Now, From)!;

        var body = Assert.IsType<MultipartAlternative>(message.Body);
        Assert.Equal(2, body.Count);
        Assert.Equal("text/plain", body[0].ContentType.MimeType);
        Assert.Equal("text/html", body[1].ContentType.MimeType);
        Assert.Equal("Garden room — 7 nights", message.TextBody);
        Assert.Equal("<p>Garden room</p>", message.HtmlBody);
    }



    [Fact]
    public void Message_when_the_mail_has_no_sender_name_is_from_the_bare_sender_address()
    {
        var message = SmtpMailClient.Message(Mail, Now, From)!;

        var from = Assert.IsType<MailboxAddress>(Assert.Single(message.From));
        Assert.Equal(From, from.Address);
        Assert.Null(from.Name);
    }



    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Message_when_the_sender_name_is_blank_is_from_the_bare_sender_address(string name)
    {
        var message = SmtpMailClient.Message(Mail with { SenderDisplayName = name }, Now, From)!;

        Assert.Null(Assert.IsType<MailboxAddress>(Assert.Single(message.From)).Name);
    }



    [Fact]
    public void Message_when_the_mail_has_a_sender_name_shows_it_with_the_sender_address_encoded_by_mimekit()
    {
        var message = SmtpMailClient.Message(Mail with { SenderDisplayName = "Barefoot Résumé" }, Now, From)!;

        var from = Assert.IsType<MailboxAddress>(Assert.Single(message.From));
        Assert.Equal("Barefoot Résumé", from.Name);
        Assert.Equal(From, from.Address);
        Assert.StartsWith("Barefoot =?utf-8?", from.ToString(encode: true), StringComparison.Ordinal);
        Assert.EndsWith("?= <digests@example.com>", from.ToString(encode: true), StringComparison.Ordinal);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task SendAsync_when_no_sender_address_is_set_names_its_key(string? fromAddress)
    {
        var client = new SmtpMailClient(Options.Create(new SmtpOptions { Host = "smtp.example.com" }), Options.Create(new MailOptions { FromAddress = fromAddress }), TestClock.At(Now));

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => client.SendAsync(Mail, CancellationToken.None));

        Assert.Equal("Mail:FromAddress is not set, so no mail can be handed to a mail server.", thrown.Message);
    }



    [Theory]
    [InlineData("")]
    [InlineData("lee@example.com, sam@example.com")]
    public void Message_when_the_address_is_not_one_mailbox_is_null(string address)
    {
        Assert.Null(SmtpMailClient.Message(Mail with { ToAddress = address }, Now, From));
    }



    [Fact]
    public async Task SendAsync_when_the_address_is_not_one_mailbox_answers_failed_without_reaching_a_server()
    {
        var client = new SmtpMailClient(Options.Create(new SmtpOptions()), Options.Create(new MailOptions { FromAddress = From }), TestClock.At(Now));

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
    public void SmtpMailClient_when_given_no_options_no_mail_options_or_no_clock_throws()
    {
        var options = Options.Create(new SmtpOptions());
        var mail = Options.Create(new MailOptions());

        Assert.Throws<ArgumentNullException>("options", () => new SmtpMailClient(null!, mail, TestClock.At(Now)));
        Assert.Throws<ArgumentNullException>("mail", () => new SmtpMailClient(options, null!, TestClock.At(Now)));
        Assert.Throws<ArgumentNullException>("clock", () => new SmtpMailClient(options, mail, null!));
    }



    [Fact]
    public async Task SendAsync_when_given_no_mail_throws()
    {
        var client = new SmtpMailClient(Options.Create(new SmtpOptions()), Options.Create(new MailOptions { FromAddress = From }), TestClock.At(Now));

        await Assert.ThrowsAsync<ArgumentNullException>("mail", () => client.SendAsync(null!, CancellationToken.None));
    }
}
