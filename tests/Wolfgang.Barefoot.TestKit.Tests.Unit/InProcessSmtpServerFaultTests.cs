using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InProcessSmtpServerFaultTests : IAsyncLifetime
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



    [Theory]
    [InlineData("AUTH PLAIN")]
    [InlineData("AUTH LOGIN")]
    public async Task Converse_when_AUTH_carries_no_credentials_answers_501_and_keeps_the_conversation(string auth)
    {
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, _server.Port);
        using var reader = new StreamReader(tcp.GetStream(), Encoding.UTF8);
        await using var writer = new StreamWriter(tcp.GetStream(), new UTF8Encoding(false));
        writer.NewLine = "\r\n";
        writer.AutoFlush = true;
        await reader.ReadLineAsync();

        await writer.WriteLineAsync(auth);
        Assert.Equal("501 5.5.2 Cannot decode the credentials", await reader.ReadLineAsync());

        await writer.WriteLineAsync("QUIT");
        Assert.Equal("221 2.0.0 Bye", await reader.ReadLineAsync());
    }



    [Fact]
    public async Task Converse_when_a_client_sent_AUTH_without_credentials_greets_the_next_client()
    {
        using (var first = new TcpClient())
        {
            await first.ConnectAsync(IPAddress.Loopback, _server.Port);
            using var reader = new StreamReader(first.GetStream(), Encoding.UTF8);
            await using var writer = new StreamWriter(first.GetStream(), new UTF8Encoding(false));
            writer.NewLine = "\r\n";
            writer.AutoFlush = true;
            await reader.ReadLineAsync();
            await writer.WriteLineAsync("AUTH LOGIN");
            await reader.ReadLineAsync();
        }

        using var second = new TcpClient();
        await second.ConnectAsync(IPAddress.Loopback, _server.Port);
        using var secondReader = new StreamReader(second.GetStream(), Encoding.UTF8);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        Assert.Equal("220 smtp.example.com ready", await secondReader.ReadLineAsync(timeout.Token));
    }



    [Fact]
    public async Task DisposeAsync_when_called_a_second_time_does_nothing()
    {
        var server = InProcessSmtpServer.Start();
        await server.DisposeAsync();

        var second = await Record.ExceptionAsync(() => server.DisposeAsync().AsTask());

        Assert.Null(second);
    }
}
