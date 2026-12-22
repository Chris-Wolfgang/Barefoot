using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

/// <summary>The sender refusal and the missing sign-in of <see cref="InProcessSmtpServer"/> (Barefoot#881).</summary>
public sealed class InProcessSmtpServerRefusalTests : IAsyncLifetime
{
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
    public async Task Converse_when_told_to_refuse_the_sender_answers_mail_from_with_the_refusal()
    {
        _server.SenderRefusal = "530 5.7.0 Authentication required";

        var replies = await ConverseAsync("MAIL FROM:<digests@example.com>", "QUIT");

        Assert.Equal(["530 5.7.0 Authentication required", "221 2.0.0 Bye"], replies);
        Assert.Empty(_server.Received);
    }



    [Fact]
    public async Task Converse_when_told_to_offer_no_sign_in_answers_ehlo_without_auth()
    {
        _server.OffersNoSignIn = true;

        var replies = await ConverseAsync("EHLO me", "QUIT");

        Assert.Equal(["250 smtp.example.com", "221 2.0.0 Bye"], replies);
    }



    private async Task<List<string?>> ConverseAsync(params string[] lines)
    {
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, _server.Port);
        using var reader = new StreamReader(tcp.GetStream(), Encoding.UTF8);
        await using var writer = new StreamWriter(tcp.GetStream(), new UTF8Encoding(false));
        writer.NewLine = "\r\n";
        writer.AutoFlush = true;
        await reader.ReadLineAsync();
        var replies = new List<string?>();

        foreach (var line in lines)
        {
            await writer.WriteLineAsync(line);
            replies.Add(await reader.ReadLineAsync());
        }

        return replies;
    }
}
