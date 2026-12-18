using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Business.Users;

/// <summary>
/// Reads a person's <i>sessions valid after</i> instant through the instance's
/// <see cref="SessionCache"/> (ADR 0005).
/// </summary>
public sealed class CachedSessionValidity : ISessionValidity
{
    private readonly SessionCache _cache;

    private readonly IUserStore _store;

    private readonly TimeProvider _clock;



    /// <summary>
    /// Makes a reader.
    /// </summary>
    /// <param name="cache">The instance's cache.</param>
    /// <param name="store">Reads the person's row.</param>
    /// <param name="clock">Tells how old a cached read is.</param>
    public CachedSessionValidity
    (
        SessionCache cache,
        IUserStore store,
        TimeProvider clock
    )
    {
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(clock);

        _cache = cache;
        _store = store;
        _clock = clock;
    }



    /// <inheritdoc />
    public ValueTask<DateTimeOffset?> ValidAfterAsync(Guid oid, CancellationToken cancellationToken)
    {
        return _cache.ValidAfterAsync(oid, _store, _clock, cancellationToken);
    }
}
