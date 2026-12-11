using System.Text;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.Mail;
using Wolfgang.Barefoot.Core.Mail;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Mail;

public sealed class PickupFolderMailClientTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 6, 40, 0, TimeSpan.Zero);

    private static readonly OutgoingMail Mail = new("lee@example.com", "Winter week · from $4,800", "<p>Garden room</p>", "Garden room — 7 nights");

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "barefoot-pickup-" + Guid.NewGuid().ToString("N"));



    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }



    [Fact]
    public async Task SendAsync_when_the_folder_is_set_writes_one_eml_file_and_answers_sent()
    {
        var outcome = await ClientFor(_folder).SendAsync(Mail, CancellationToken.None);

        var file = Assert.Single(Directory.GetFiles(_folder));
        Assert.True(outcome.IsSent);
        Assert.StartsWith("20270301T0640000000000Z-", Path.GetFileName(file), StringComparison.Ordinal);
        Assert.EndsWith(".eml", file, StringComparison.Ordinal);
        Assert.Equal(PickupFolderMailClient.Message(Mail, Now), await File.ReadAllTextAsync(file, Encoding.ASCII));
    }



    [Fact]
    public async Task SendAsync_when_two_messages_go_at_the_same_moment_writes_two_files()
    {
        var client = ClientFor(_folder);

        await client.SendAsync(Mail, CancellationToken.None);
        await client.SendAsync(Mail with { ToAddress = "sam@example.com" }, CancellationToken.None);

        Assert.Equal(2, Directory.GetFiles(_folder).Length);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task SendAsync_when_the_folder_is_not_set_names_its_key(string? folder)
    {
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => ClientFor(folder).SendAsync(Mail, CancellationToken.None));

        Assert.Equal("Mail:PickupFolder is not set, so no mail can be handed over.", thrown.Message);
    }



    [Fact]
    public async Task SendAsync_when_the_folder_cannot_be_written_answers_failed_with_the_reason()
    {
        Directory.CreateDirectory(_folder);
        var blocked = Path.Combine(_folder, "a-file");
        await File.WriteAllTextAsync(blocked, "not a folder");

        var outcome = await ClientFor(blocked).SendAsync(Mail, CancellationToken.None);

        Assert.False(outcome.IsSent);
        Assert.StartsWith("The message could not be written to the pickup folder: ", outcome.Error, StringComparison.Ordinal);
    }



    [Fact]
    public void Message_when_written_holds_the_address_the_encoded_subject_and_both_bodies()
    {
        var message = PickupFolderMailClient.Message(Mail, Now);

        Assert.Equal
        (
            "To: lee@example.com\r\n"
            + "Subject: =?utf-8?B?" + Base64(Mail.Subject) + "?=\r\n"
            + "Date: Mon, 01 Mar 2027 06:40:00 GMT\r\n"
            + "MIME-Version: 1.0\r\n"
            + "Content-Type: multipart/alternative; boundary=\"barefoot-alternative\"\r\n"
            + "\r\n"
            + "--barefoot-alternative\r\n"
            + "Content-Type: text/plain; charset=utf-8\r\n"
            + "Content-Transfer-Encoding: base64\r\n"
            + "\r\n"
            + Base64(Mail.TextBody) + "\r\n"
            + "--barefoot-alternative\r\n"
            + "Content-Type: text/html; charset=utf-8\r\n"
            + "Content-Transfer-Encoding: base64\r\n"
            + "\r\n"
            + Base64(Mail.HtmlBody) + "\r\n"
            + "--barefoot-alternative--\r\n",
            message
        );
    }



    [Fact]
    public void Message_when_a_body_is_long_breaks_its_base64_into_lines()
    {
        var message = PickupFolderMailClient.Message(Mail with { TextBody = new string('x', 200) }, Now);

        Assert.Contains("\r\n" + Base64(new string('x', 57)) + "\r\n", message, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Constructor_when_given_no_options_or_clock_throws_and_SendAsync_refuses_no_mail()
    {
        Assert.Throws<ArgumentNullException>("options", () => new PickupFolderMailClient(null!, TestClock.At(Now)));
        Assert.Throws<ArgumentNullException>("clock", () => new PickupFolderMailClient(Options.Create(new MailOptions()), null!));
        await Assert.ThrowsAsync<ArgumentNullException>("mail", () => ClientFor(_folder).SendAsync(null!, CancellationToken.None));
    }



    private static PickupFolderMailClient ClientFor(string? folder)
    {
        return new PickupFolderMailClient(Options.Create(new MailOptions { PickupFolder = folder }), TestClock.At(Now));
    }



    private static string Base64(string text)
    {
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
    }
}
