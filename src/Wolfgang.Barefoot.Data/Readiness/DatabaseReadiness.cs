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
    /// The state and the values that go with it, read together under the gate a probe writes them under,
    /// so a reader never pairs one state with another's values. It starts no probe.
    /// </summary>
    public ReadinessSnapshot Snapshot()
    {
        lock (_gate)
        {
            return new ReadinessSnapshot(State, Attempts, Elapsed, ResetsAtUtc, Schema);
        }
    }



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

        // The state and the values that go with it change together, under the gate Snapshot reads them under.
        lock (_gate)
        {
            _probedAt = _clock.GetUtcNow();
            Elapsed = _probedAt - started;
            _inFlight = null;
            outcome.Apply(this);
            Move(outcome.State);
        }
    }



    private async Task<ProbeOutcome> ReadAsync()
    {
        try
        {
            var schema = await _probe(CancellationToken.None).ConfigureAwait(false);

            var state = schema.State switch
            {
                SchemaState.MissingMigration => ReadinessState.MissingMigration,
                SchemaState.NewerSchema => ReadinessState.NewerSchema,
                _ => ReadinessState.Ready,
            };

            return ProbeOutcome.Answered(state, schema);
        }
#pragma warning disable CA1031 // Any failure to reach the database is a state to report, never an exception for the request.
        catch (Exception failure)
#pragma warning restore CA1031
        {
            return _quota.IsExhausted(failure)
                ? ProbeOutcome.QuotaExhausted(failure, FreeQuotaClassifier.ResetsAtUtc(_clock.GetUtcNow()))
                : ProbeOutcome.Unavailable(failure);
        }
    }



    private void Move(ReadinessState state)
    {
        State = state;
        Changed?.Invoke(this, new ReadinessChangedEventArgs(state));
    }



    /// <summary>What one probe found, applied to the readiness under its gate.</summary>
    private sealed class ProbeOutcome
    {
        private readonly SchemaStatus? _schema;

        private readonly Exception? _failure;

        private readonly DateTimeOffset? _resetsAtUtc;



        private ProbeOutcome(ReadinessState state, SchemaStatus? schema, Exception? failure, DateTimeOffset? resetsAtUtc)
        {
            State = state;
            _schema = schema;
            _failure = failure;
            _resetsAtUtc = resetsAtUtc;
        }



        public ReadinessState State { get; }



        public static ProbeOutcome Answered(ReadinessState state, SchemaStatus schema)
        {
            return new ProbeOutcome(state, schema, failure: null, resetsAtUtc: null);
        }



        public static ProbeOutcome QuotaExhausted(Exception failure, DateTimeOffset resetsAtUtc)
        {
            return new ProbeOutcome(ReadinessState.QuotaExhausted, schema: null, failure, resetsAtUtc);
        }



        public static ProbeOutcome Unavailable(Exception failure)
        {
            return new ProbeOutcome(ReadinessState.Unavailable, schema: null, failure, resetsAtUtc: null);
        }



        /// <summary>
        /// Sets what the probe found: an answer replaces the schema and clears the error and the reset;
        /// a failure keeps the schema of the last answer.
        /// </summary>
        public void Apply(DatabaseReadiness readiness)
        {
            if (_failure is null)
            {
                readiness.Schema = _schema;
                readiness.LastError = null;
                readiness.ResetsAtUtc = null;

                return;
            }

            readiness.LastError = _failure;

            if (State == ReadinessState.QuotaExhausted)
            {
                readiness.ResetsAtUtc = _resetsAtUtc;
            }
        }
    }
}
