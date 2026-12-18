using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Business.Users;

/// <summary>
/// The <i>sessions valid after</i> instant of each person, as one API instance last read it from
/// their row (ADR 0005: the row is read per request, with a short cache). There is one cache per
/// instance; every <see cref="CachedSessionValidity"/> of the instance shares it.
/// </summary>
/// <remarks>
/// A person's instant is read again when it is asked for and the last read is
/// <see cref="Lifetime"/> old or older, never from a timer: a query in the background would keep the
/// serverless database awake (ADR 0001). A sign-out everywhere therefore takes effect on an instance
/// within <see cref="Lifetime"/>.
/// </remarks>
public sealed class SessionCache
{
    /// <summary>How long one read of a person's instant is used before their row is read again.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);

    private readonly ConcurrentDictionary<Guid, Entry> _entries = new();



    /// <summary>
    /// The person's instant, read from the store when it has not been read yet or the last read is
    /// too old.
    /// </summary>
    /// <param name="oid">The person's object id in the directory.</param>
    /// <param name="store">Reads the person's row.</param>
    /// <param name="clock">Tells how old a read is.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    internal async ValueTask<DateTimeOffset?> ValidAfterAsync
    (
        Guid oid,
        IUserStore store,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var now = clock.GetUtcNow();

        if (_entries.TryGetValue(oid, out var entry) && now - entry.ReadUtc < Lifetime)
        {
            return entry.ValidAfterUtc;
        }

        var user = await store
            .FindAsync(oid, cancellationToken)
            .ConfigureAwait(false);

        var validAfterUtc = user?.SessionsValidAfterUtc;
        _entries[oid] = new Entry(validAfterUtc, now);

        return validAfterUtc;
    }



    /// <summary>One read of a person's instant, and when it was made.</summary>
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct Entry(DateTimeOffset? ValidAfterUtc, DateTimeOffset ReadUtc);
}
