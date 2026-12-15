using System.Security.Cryptography;
using Wolfgang.Barefoot.Contracts.Runs;

namespace Wolfgang.Barefoot.Obe.Pacing;

/// <summary>
/// Keeps lookups one at a time and apart: before each lookup but the first, it waits the run's
/// delay plus a random part of its jitter, counted from when the previous lookup ended (DESIGN §3;
/// Barefoot#86). Room and flight lookups share one pacer, so both keep the same distance from the
/// site.
/// </summary>
/// <remarks>
/// The values come with the run (<see cref="WorkerSettings"/>, ADR 0011 §9); the pacer reads no
/// settings of its own. It is not safe for two lookups at once, which the scraper never runs.
/// </remarks>
public sealed class LookupPacer
{
    private readonly TimeSpan _delay;
    private readonly int _jitterMs;
    private readonly TimeProvider _clock;
    private readonly Func<int, int> _jitter;
    private DateTimeOffset? _lastEnded;



    /// <summary>
    /// Creates a pacer for a run.
    /// </summary>
    /// <param name="settings">The run's politeness values.</param>
    /// <param name="clock">The clock to wait on.</param>
    /// <exception cref="ArgumentNullException"><paramref name="settings"/> or <paramref name="clock"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The delay or the jitter is negative.</exception>
    public LookupPacer(WorkerSettings settings, TimeProvider clock)
        : this(settings, clock, static most => RandomNumberGenerator.GetInt32(most + 1))
    {
    }



    /// <summary>
    /// Creates a pacer whose jitter a test chooses.
    /// </summary>
    /// <param name="settings">The run's politeness values.</param>
    /// <param name="clock">The clock to wait on.</param>
    /// <param name="jitter">Given the most jitter in milliseconds, the jitter to add, 0 to that most.</param>
    internal LookupPacer(WorkerSettings settings, TimeProvider clock, Func<int, int> jitter)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(jitter);

        if (settings.PolitenessDelayMs < 0 || settings.PolitenessJitterMs < 0)
        {
            throw new ArgumentOutOfRangeException
            (
                nameof(settings),
                settings,
                "The politeness delay and jitter are 0 or more milliseconds."
            );
        }

        _delay = TimeSpan.FromMilliseconds(settings.PolitenessDelayMs);
        _jitterMs = settings.PolitenessJitterMs;
        _clock = clock;
        _jitter = jitter;
    }



    /// <summary>
    /// Waits until the next lookup may start. The first lookup starts at once.
    /// </summary>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes when the lookup may start.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public Task WaitTurnAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_lastEnded is not { } ended)
        {
            return Task.CompletedTask;
        }

        var pause = _delay + TimeSpan.FromMilliseconds(_jitter(_jitterMs));
        var left = ended + pause - _clock.GetUtcNow();

        return left > TimeSpan.Zero
            ? Task.Delay(left, _clock, cancellationToken)
            : Task.CompletedTask;
    }



    /// <summary>
    /// Records that a lookup has ended, whether it succeeded or not. The next pause counts from here.
    /// </summary>
    public void LookupEnded() => _lastEnded = _clock.GetUtcNow();
}
