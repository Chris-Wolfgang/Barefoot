using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// A mail server for tests, on a loopback port of its own: it speaks just enough SMTP, in the clear,
/// for a client to sign in with <c>AUTH PLAIN</c> and send, and keeps every message it took. A test
/// can make it refuse the sender, the recipients or the sign-in, offer no sign-in at all, or drop the
/// connection once a message is taken.
/// It serves one connection at a time.
/// </summary>
public sealed class InProcessSmtpServer : IAsyncDisposable
{
    private readonly TcpListener _listener;

    private readonly CancellationTokenSource _stop = new();

    private readonly List<ReceivedSmtpMessage> _received = [];

    private const int VerbLength = 4;

    private readonly SemaphoreSlim _stopped = new(0, 1);



    private InProcessSmtpServer()
    {
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        _ = ServeAsync();
    }



    /// <summary>The port it listens on, on <c>127.0.0.1</c>.</summary>
    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    /// <summary>The messages it took, in the order sent.</summary>
    public IReadOnlyList<ReceivedSmtpMessage> Received => _received;

    /// <summary>The reply to every <c>RCPT TO</c>, such as <c>550 5.1.1 No such user</c>; <see langword="null"/> to take every recipient.</summary>
    public string? RecipientRefusal { get; set; }

    /// <summary>The reply to every <c>MAIL FROM</c>, such as <c>530 5.7.0 Authentication required</c>; <see langword="null"/> to take every sender.</summary>
    public string? SenderRefusal { get; set; }

    /// <summary>Whether every <c>AUTH</c> is refused with <c>535</c>.</summary>
    public bool RefusesSignIn { get; set; }

    /// <summary>Whether the reply to <c>EHLO</c> leaves out <c>AUTH</c>, so a client has no way to sign in.</summary>
    public bool OffersNoSignIn { get; set; }

    /// <summary>Whether the connection is closed right after a message is taken and acknowledged, before the client quits.</summary>
    public bool DropsAfterMessage { get; set; }



    /// <summary>
    /// Starts a server on a free loopback port.
    /// </summary>
    public static InProcessSmtpServer Start()
    {
        return new InProcessSmtpServer();
    }



    /// <summary>Stops listening and waits for the connection being served to end.</summary>
    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();

        // Stryker disable once Statement : waiting only keeps the semaphore alive until the serving loop releases it; without it the release fails in the background, where no test can see it.
        await _stopped.WaitAsync(CancellationToken.None);

        // Stryker disable once Statement : disposing a semaphore and a token source no one uses again changes nothing a test can see.
        _stopped.Dispose();

        // Stryker disable once Statement : disposing a semaphore and a token source no one uses again changes nothing a test can see.
        _stop.Dispose();
    }



    private async Task ServeAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                try
                {
                    using var connection = await _listener.AcceptTcpClientAsync(_stop.Token);
                    await ConverseAsync(connection.GetStream(), _stop.Token);
                }
                catch (Exception exception) when (exception is OperationCanceledException or IOException)
                {
                    // Stopped, or the client went away without quitting. A reset connection throws on
                    // Windows and reads as the end on Linux, so both end up here or at the end of the
                    // conversation; either way the next client is served until the server is stopped.
                }
            }
        }
        finally
        {
            _stopped.Release();
        }
    }



    private async Task ConverseAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.NewLine = "\r\n";
        writer.AutoFlush = true;

        await writer.WriteLineAsync("220 smtp.example.com ready");

        var sender = string.Empty;
        var recipients = new List<string>();
        string? signIn = null;

        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            var verb = line[..Math.Min(VerbLength, line.Length)].ToUpperInvariant();

            switch (verb)
            {
                case "EHLO" when OffersNoSignIn:
                    await writer.WriteLineAsync("250 smtp.example.com");
                    break;
                case "EHLO":
                    await writer.WriteLineAsync("250-smtp.example.com");
                    await writer.WriteLineAsync("250 AUTH PLAIN");
                    break;
                case "AUTH" when RefusesSignIn:
                    await writer.WriteLineAsync("535 5.7.8 Authentication credentials invalid");
                    break;
                case "AUTH":
                    signIn = Encoding.UTF8.GetString(Convert.FromBase64String(line[(line.LastIndexOf(' ') + 1)..]));
                    await writer.WriteLineAsync("235 2.7.0 Authentication successful");
                    break;
                case "MAIL" when SenderRefusal is { } senderRefusal:
                    await writer.WriteLineAsync(senderRefusal);
                    break;
                case "MAIL":
                    sender = After(line);
                    await writer.WriteLineAsync("250 2.1.0 OK");
                    break;
                case "RCPT" when RecipientRefusal is { } refusal:
                    await writer.WriteLineAsync(refusal);
                    break;
                case "RCPT":
                    recipients.Add(After(line));
                    await writer.WriteLineAsync("250 2.1.5 OK");
                    break;
                case "DATA":
                    await writer.WriteLineAsync("354 End data with <CR><LF>.<CR><LF>");
                    _received.Add(new ReceivedSmtpMessage(sender, recipients.ToList(), signIn, await DataAsync(reader, cancellationToken)));
                    await writer.WriteLineAsync("250 2.0.0 OK");

                    if (DropsAfterMessage)
                    {
                        return;
                    }

                    break;
                case "QUIT":
                    await writer.WriteLineAsync("221 2.0.0 Bye");
                    return;
                default:
                    await writer.WriteLineAsync("250 OK");
                    break;
            }
        }
    }



    private static string After(string line)
    {
        return line[(line.IndexOf(':', StringComparison.Ordinal) + 1)..].Trim();
    }



    private static async Task<string> DataAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        var data = new StringBuilder();

        while (await reader.ReadLineAsync(cancellationToken) is { } line && !string.Equals(line, ".", StringComparison.Ordinal))
        {
            data.Append(line.StartsWith('.') ? line[1..] : line).Append("\r\n");
        }

        return data.ToString();
    }
}
