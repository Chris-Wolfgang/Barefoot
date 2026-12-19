using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InProcessSmtpServerTests : IAsyncLifetime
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
    public async Task Converse_when_a_client_connects_greets_it_with_no_byte_order_mark()
    {
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, _server.Port);
        var buffer = new byte[3];

        await tcp.GetStream().ReadExactlyAsync(buffer);

        Assert.Equal("220", Encoding.ASCII.GetString(buffer));
    }



    [Fact]
    public async Task Converse_when_a_client_signs_in_and_sends_keeps_the_message_with_its_envelope()
    {
        await using var client = await Client.ConnectAsync(_server.Port);

        Assert.Equal("220 smtp.example.com ready", await client.ReadAsync());
        Assert.Equal("250-smtp.example.com", await client.SendAsync("EHLO me"));
        Assert.Equal("250 AUTH PLAIN", await client.ReadAsync());
        Assert.Equal("235 2.7.0 Authentication successful", await client.SendAsync("AUTH PLAIN " + Convert.ToBase64String(Encoding.UTF8.GetBytes("\0lee\0pw"))));
        Assert.Equal("250 2.1.0 OK", await client.SendAsync("MAIL FROM:<digests@example.com>"));
        Assert.Equal("250 2.1.5 OK", await client.SendAsync("RCPT TO: <lee@example.com>"));
        Assert.Equal("354 End data with <CR><LF>.<CR><LF>", await client.SendAsync("DATA"));
        await client.WriteAsync("Subject: hi");
        await client.WriteAsync("..dotted");
        Assert.Equal("250 2.0.0 OK", await client.SendAsync("."));
        Assert.Equal("250 OK", await client.SendAsync("NOOP"));
        Assert.Equal("250 OK", await client.SendAsync("HI"));
        Assert.Equal("250 OK", await client.SendAsync("RS"));
        Assert.Equal("221 2.0.0 Bye", await client.SendAsync("QUIT"));

        var received = Assert.Single(_server.Received);
        Assert.Equal("<digests@example.com>", received.Sender);
        Assert.Equal(["<lee@example.com>"], received.Recipients);
        Assert.Equal("\0lee\0pw", received.SignIn);
        Assert.Equal("Subject: hi\r\n.dotted\r\n", received.Data);
    }



    [Fact]
    public async Task Converse_when_told_to_refuse_answers_the_recipients_and_the_sign_in_with_the_refusals()
    {
        _server.RecipientRefusal = "550 5.1.1 No such user";
        _server.RefusesSignIn = true;
        await using var client = await Client.ConnectAsync(_server.Port);
        await client.ReadAsync();

        Assert.Equal("535 5.7.8 Authentication credentials invalid", await client.SendAsync("AUTH PLAIN AGxlZQBwdw=="));
        Assert.Equal("550 5.1.1 No such user", await client.SendAsync("RCPT TO:<lee@example.com>"));
        Assert.Equal("221 2.0.0 Bye", await client.SendAsync("QUIT"));
        Assert.Empty(_server.Received);
    }



    [Fact]
    public async Task Converse_when_told_to_drop_closes_the_connection_once_a_message_is_acknowledged()
    {
        _server.DropsAfterMessage = true;
        await using var client = await Client.ConnectAsync(_server.Port);
        await client.ReadAsync();

        await client.SendAsync("DATA");
        Assert.Equal("250 2.0.0 OK", await client.SendAsync("."));
        Assert.Null(await client.ReadAsync());

        var received = Assert.Single(_server.Received);
        Assert.Equal(string.Empty, received.Sender);
        Assert.Empty(received.Recipients);
        Assert.Null(received.SignIn);
        Assert.Equal(string.Empty, received.Data);
    }



    [Fact]
    public async Task Converse_when_the_client_resets_the_connection_serves_the_next_client()
    {
        await using (var first = await Client.ConnectAsync(_server.Port))
        {
            await first.ReadAsync();
            first.Reset();
        }

        await using var second = await Client.ConnectAsync(_server.Port);

        Assert.Equal("220 smtp.example.com ready", await second.ReadAsync());
    }



    [Fact]
    public async Task Converse_when_the_data_never_ends_keeps_what_came_before_the_client_went_away()
    {
        await using (var client = await Client.ConnectAsync(_server.Port))
        {
            await client.ReadAsync();
            await client.SendAsync("DATA");
            await client.WriteAsync("half");
        }

        await using var next = await Client.ConnectAsync(_server.Port);
        await next.ReadAsync();

        Assert.Equal("half\r\n", Assert.Single(_server.Received).Data);
    }



    [Fact]
    public async Task DisposeAsync_when_a_client_is_connected_stops_serving()
    {
        var server = InProcessSmtpServer.Start();
        await using var client = await Client.ConnectAsync(server.Port);
        await client.ReadAsync();

        await server.DisposeAsync();

        Assert.Null(await client.ReadAsync());
    }



    [Fact]
    public async Task DisposeAsync_when_done_stops_listening_on_its_port()
    {
        var server = InProcessSmtpServer.Start();
        var port = server.Port;

        await server.DisposeAsync();

        using var tcp = new TcpClient();
        await Assert.ThrowsAsync<SocketException>(() => tcp.ConnectAsync(IPAddress.Loopback, port));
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

            return new Client(tcp);
        }



        public void Reset()
        {
            _tcp.Client.LingerState = new LingerOption(enable: true, seconds: 0);
        }



        public async Task WriteAsync(string line)
        {
            await _writer.WriteLineAsync(line);
        }



        public async Task<string?> SendAsync(string line)
        {
            await WriteAsync(line);

            return await ReadAsync();
        }



        public async Task<string?> ReadAsync()
        {
            return await _reader.ReadLineAsync();
        }



        public async ValueTask DisposeAsync()
        {
            await _writer.DisposeAsync();
            _reader.Dispose();
            _tcp.Dispose();
        }
    }
}
