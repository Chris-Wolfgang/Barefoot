using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InProcessSmtpServerEnvelopeTests : IAsyncLifetime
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
    public async Task Converse_when_two_messages_share_a_connection_keeps_each_with_only_its_own_envelope()
    {
        await using var client = await Client.ConnectAsync(_server.Port);

        await client.SendAsync("AUTH PLAIN " + Convert.ToBase64String(Encoding.UTF8.GetBytes("\0lee\0pw")));
        await client.SendAsync("MAIL FROM:<a-sender@x.test>");
        await client.SendAsync("RCPT TO:<a@x.test>");
        await client.SendMessageAsync("first");
        await client.SendAsync("RCPT TO:<b@x.test>");
        await client.SendMessageAsync("second");

        Assert.Collection
        (
            _server.Received,
            first =>
            {
                Assert.Equal("<a-sender@x.test>", first.Sender);
                Assert.Equal(["<a@x.test>"], first.Recipients);
            },
            second =>
            {
                Assert.Equal(string.Empty, second.Sender);
                Assert.Equal(["<b@x.test>"], second.Recipients);
                Assert.Equal("\0lee\0pw", second.SignIn);
            }
        );
    }



    [Fact]
    public async Task Converse_when_MAIL_starts_a_new_envelope_drops_the_recipients_gathered_before_it()
    {
        await using var client = await Client.ConnectAsync(_server.Port);

        await client.SendAsync("MAIL FROM:<old@x.test>");
        await client.SendAsync("RCPT TO:<a@x.test>");
        await client.SendAsync("MAIL FROM:<new@x.test>");
        await client.SendAsync("RCPT TO:<b@x.test>");
        await client.SendMessageAsync("body");

        var received = Assert.Single(_server.Received);
        Assert.Equal("<new@x.test>", received.Sender);
        Assert.Equal(["<b@x.test>"], received.Recipients);
    }



    [Fact]
    public async Task Converse_when_the_client_sends_RSET_clears_the_envelope_and_acknowledges_it()
    {
        await using var client = await Client.ConnectAsync(_server.Port);

        await client.SendAsync("MAIL FROM:<old@x.test>");
        await client.SendAsync("RCPT TO:<a@x.test>");

        Assert.Equal("250 2.0.0 OK", await client.SendAsync("RSET"));

        await client.SendAsync("RCPT TO:<b@x.test>");
        await client.SendMessageAsync("body");

        var received = Assert.Single(_server.Received);
        Assert.Equal(string.Empty, received.Sender);
        Assert.Equal(["<b@x.test>"], received.Recipients);
    }



    private sealed class Client : IAsyncDisposable
    {
        private readonly TcpClient _tcp;

        private readonly StreamReader _reader;

        private readonly StreamWriter _writer;



        private Client(TcpClient tcp)
        {
            _tcp = tcp;
            _reader = new StreamReader(tcp.GetStream(), Encoding.UTF8);
            _writer = new StreamWriter(tcp.GetStream(), new UTF8Encoding(false)) { NewLine = "\r\n", AutoFlush = true };
        }



        public static async Task<Client> ConnectAsync(int port)
        {
            var tcp = new TcpClient();
            await tcp.ConnectAsync(IPAddress.Loopback, port);
            var client = new Client(tcp);
            await client._reader.ReadLineAsync();

            return client;
        }



        public async Task<string?> SendAsync(string line)
        {
            await _writer.WriteLineAsync(line);

            return await _reader.ReadLineAsync();
        }



        public async Task SendMessageAsync(string body)
        {
            await SendAsync("DATA");
            await _writer.WriteLineAsync(body);
            await SendAsync(".");
        }



        public async ValueTask DisposeAsync()
        {
            await _writer.DisposeAsync();
            _reader.Dispose();
            _tcp.Dispose();
        }
    }
}
