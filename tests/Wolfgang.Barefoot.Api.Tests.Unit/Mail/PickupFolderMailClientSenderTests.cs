using System.Text;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.Mail;
using Wolfgang.Barefoot.Core.Mail;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Mail;

/// <summary>The <c>From</c> line of a message the pickup folder writes (Barefoot#111).</summary>
public sealed class PickupFolderMailClientSenderTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 6, 40, 0, TimeSpan.Zero);

    private static readonly OutgoingMail Mail = new("lee@example.com", "Winter week", "<p>Garden room</p>", "Garden room", "Barefoot Vacation");

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "barefoot-pickup-" + Guid.NewGuid().ToString("N"));



    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }



    [Fact]
    public void Message_when_there_is_a_sender_address_and_name_starts_with_the_encoded_name_and_the_address()
    {
        var message = PickupFolderMailClient.Message(Mail, Now, "digests@barefoot.example");

        Assert.StartsWith
        (
            "From: =?utf-8?B?" + Base64("Barefoot Vacation") + "?= <digests@barefoot.example>\r\n"
            + "To: lee@example.com\r\n",
            message,
            StringComparison.Ordinal
        );
    }



    [Fact]
    public void Message_when_the_name_is_not_ascii_keeps_every_character_of_it()
    {
        var message = PickupFolderMailClient.Message(Mail with { SenderDisplayName = "Lee's résumé" }, Now, "digests@barefoot.example");

        Assert.StartsWith("From: =?utf-8?B?" + Base64("Lee's résumé") + "?= <", message, StringComparison.Ordinal);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Message_when_the_message_has_no_name_gives_the_bare_address(string? name)
    {
        var message = PickupFolderMailClient.Message(Mail with { SenderDisplayName = name }, Now, "digests@barefoot.example");

        Assert.StartsWith("From: <digests@barefoot.example>\r\nTo: ", message, StringComparison.Ordinal);
    }



    [Fact]
    public void Message_when_there_is_no_sender_address_has_no_from_line()
    {
        var message = PickupFolderMailClient.Message(Mail, Now, fromAddress: null);

        Assert.StartsWith("To: lee@example.com\r\n", message, StringComparison.Ordinal);
        Assert.DoesNotContain("From:", message, StringComparison.Ordinal);
    }



    [Fact]
    public async Task SendAsync_when_a_sender_address_is_configured_writes_it_in_the_from_line()
    {
        var options = Options.Create(new MailOptions { PickupFolder = _folder, FromAddress = "digests@barefoot.example" });

        await new PickupFolderMailClient(options, TestClock.At(Now)).SendAsync(Mail, CancellationToken.None);

        var file = Assert.Single(Directory.GetFiles(_folder));
        Assert.Equal
        (
            PickupFolderMailClient.Message(Mail, Now, "digests@barefoot.example"),
            await File.ReadAllTextAsync(file, Encoding.ASCII)
        );
    }



    private static string Base64(string text)
    {
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
    }
}
