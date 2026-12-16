namespace Wolfgang.Barefoot.Hosting;

/// <summary>
/// Turns the operator's Ctrl+C into a cancellation the host's work can watch (Barefoot#87). The
/// first request cancels <see cref="Token"/> and keeps the process alive, so the work can stop
/// within seconds and say what it finished; a second request lets the process end at once.
/// </summary>
/// <remarks>
/// A host's <c>Program.cs</c> wires the console to it, the one place allowed to name the console:
/// <code>
/// using var stop = new StopSignal();
/// Console.CancelKeyPress += (_, press) => press.Cancel = stop.Request();
/// </code>
/// </remarks>
public sealed class StopSignal : IDisposable
{
    private readonly CancellationTokenSource _source = new();
    private int _requests;



    /// <summary>
    /// The token the host's work watches. It is cancelled by the first <see cref="Request"/>.
    /// </summary>
    public CancellationToken Token => _source.Token;



    /// <summary>
    /// Records one request to stop.
    /// </summary>
    /// <returns>
    /// <see langword="true"/> for the first request: the token is cancelled and the process should
    /// keep running while the work stops. <see langword="false"/> for any later one: the process
    /// may end.
    /// </returns>
    public bool Request()
    {
        if (Interlocked.Increment(ref _requests) != 1)
        {
            return false;
        }

        _source.Cancel();

        return true;
    }



    /// <inheritdoc/>
    public void Dispose() => _source.Dispose();
}
