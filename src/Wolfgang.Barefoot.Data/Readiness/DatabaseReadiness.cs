using Wolfgang.Barefoot.Data.Schema;

namespace Wolfgang.Barefoot.Data.Readiness;

/// <summary>
/// The readiness state machine of ADR 0001 §2, one per host. It owns the first contact with the
/// database and probes only when a request asks (<see cref="Check"/>), never from a timer: a
/// background probe would wake the serverless database with nobody waiting for it.
/// </summary>
/// <remarks>
/// <para>
/// One probe runs at a time. A probe reads the schema with the context's own retry budget (connect
/// timeout × retries, ADR 0001 §1), so it either answers or has spent the budget.
/// </para>
/// <para>
/// <see cref="ReadinessState.Unavailable"/>, <see cref="ReadinessState.MissingMigration"/> and
/// <see cref="ReadinessState.NewerSchema"/> are probed again on a request at most once every
/// <see cref="ReprobeInterval"/>; <see cref="ReadinessState.QuotaExhausted"/> only once
/// <see cref="ResetsAtUtc"/> has passed. <see cref="ConnectionLost"/> sends a ready host back to
/// <see cref="ReadinessState.Unknown"/>.
/// </para>
/// </remarks>
public sealed class DatabaseReadiness
{
    /// <summary>The shortest time between two probes started by requests.</summary>
    public static readonly TimeSpan ReprobeInterval = TimeSpan.FromSeconds(30);

    private readonly Func<CancellationToken, Task<SchemaStatus>> _probe;

    private readonly FreeQuotaClassifier _quota;

    private readonly TimeProvider _clock;

    private readonly Lock _gate = new();

    private Task? _inFlight;

    private DateTimeOffset _probedAt;



    /// <summary>Makes the state machine of one host, in <see cref="ReadinessState.Unknown"/>.</summary>
    /// <param name="probe">Connects and reads the schema; a failure throws.</param>
    /// <param name="quota">Tells a quota failure from any other.</param>
    /// <param name="clock">Times the probes and the quota reset.</param>
    public DatabaseReadiness
    (
        Func<CancellationToken, Task<SchemaStatus>> probe,
        FreeQuotaClassifier quota,
        TimeProvider clock
    )
    {
        ArgumentNullException.ThrowIfNull(probe);
        ArgumentNullException.ThrowIfNull(quota);
        ArgumentNullException.ThrowIfNull(clock);

        _probe = probe;
        _quota = quota;
        _clock = clock;
    }



    /// <summary>
    /// Raised after every change of <see cref="State"/>, with the new state. Handlers run while the
    /// state is held, so they must be quick and must not call back into this instance from another thread.
    /// </summary>
    public event EventHandler<ReadinessChangedEventArgs>? Changed;



    /// <summary>Where the host stands with its database.</summary>
    public ReadinessState State { get; private set; }



    /// <summary>How many probes have started.</summary>
    public int Attempts { get; private set; }



    /// <summary>How long the last probe that ended took; zero while a probe is in flight.</summary>
    public TimeSpan Elapsed { get; private set; }



    /// <summary>Why the last probe failed; <see langword="null"/> after one that answered.</summary>
    public Exception? LastError { get; private set; }



    /// <summary>When the free allowance comes back; set only in <see cref="ReadinessState.QuotaExhausted"/>.</summary>
    public DateTimeOffset? ResetsAtUtc { get; private set; }



    /// <summary>The schema the last answered probe read; <see langword="null"/> before one has.</summary>
    public SchemaStatus? Schema { get; private set; }



    /// <summary>
    /// The state a request finds, starting a probe first when the state calls for one. It never
    /// waits for the probe: a request that starts one finds <see cref="ReadinessState.Waking"/>.
    /// </summary>
    public ReadinessState Check()
    {
        lock (_gate)
        {
            if (_inFlight is null && ShouldProbe())
            {
                // A probe that answers at once has already cleared _inFlight; keep only one still running.
                var probe = ProbeAsync();
                _inFlight = probe.IsCompleted ? null : probe;
            }

            return State;
        }
    }



    /// <summary>
    /// Starts a probe when the state calls for one, waits for the probe in flight, if any, and
    /// gives the state it left.
    /// </summary>
    public async Task<ReadinessState> WaitUntilReadyAsync(CancellationToken cancellationToken)
    {
        Task? inFlight;

        lock (_gate)
        {
            Check();
            inFlight = _inFlight;
        }

        if (inFlight is not null)
        {
            await inFlight
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        return State;
    }



    /// <summary>
    /// Says a connection to the database was lost: a ready host probes again on the next request.
    /// </summary>
    public void ConnectionLost()
    {
        lock (_gate)
        {
            if (State == ReadinessState.Ready)
            {
                Move(ReadinessState.Unknown);
            }
        }
    }



    private bool ShouldProbe()
    {
        var now = _clock.GetUtcNow();

        return State switch
        {
            ReadinessState.Unknown => true,
            ReadinessState.QuotaExhausted => now >= ResetsAtUtc,
            ReadinessState.Unavailable or ReadinessState.MissingMigration or ReadinessState.NewerSchema => now - _probedAt >= ReprobeInterval,
            _ => false,
        };
    }



    private async Task ProbeAsync()
    {
        var started = _clock.GetUtcNow();
        Attempts++;
        Elapsed = TimeSpan.Zero;
        Move(ReadinessState.Waking);

        // A probe started by one request must not end when that request does.
        var outcome = await ReadAsync().ConfigureAwait(false);

        lock (_gate)
        {
            _probedAt = _clock.GetUtcNow();
            Elapsed = _probedAt - started;
            _inFlight = null;
            Move(outcome);
        }
    }



    private async Task<ReadinessState> ReadAsync()
    {
        try
        {
            var schema = await _probe(CancellationToken.None).ConfigureAwait(false);

            Schema = schema;
            LastError = null;
            ResetsAtUtc = null;

            return schema.State switch
            {
                SchemaState.MissingMigration => ReadinessState.MissingMigration,
                SchemaState.NewerSchema => ReadinessState.NewerSchema,
                _ => ReadinessState.Ready,
            };
        }
#pragma warning disable CA1031 // Any failure to reach the database is a state to report, never an exception for the request.
        catch (Exception failure)
#pragma warning restore CA1031
        {
            LastError = failure;

            if (_quota.IsExhausted(failure))
            {
                ResetsAtUtc = FreeQuotaClassifier.ResetsAtUtc(_clock.GetUtcNow());

                return ReadinessState.QuotaExhausted;
            }

            return ReadinessState.Unavailable;
        }
    }



    private void Move(ReadinessState state)
    {
        State = state;
        Changed?.Invoke(this, new ReadinessChangedEventArgs(state));
    }
}
