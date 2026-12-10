using Wolfgang.Barefoot.Contracts.Settings;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Business.Settings;

/// <summary>
/// The settings registry as an Admin reads and changes it (ADR 0011 §2 and §5): each setting of the
/// <see cref="SettingRegistry"/> with its stored value, or its default when none is stored.
/// </summary>
/// <remarks>
/// A change empties this instance's <see cref="SettingCache"/>, so every reader of the instance sees
/// it at once. The other instances see it at their next probe, within
/// <see cref="SettingCache.ProbeInterval"/> (§4).
/// </remarks>
public sealed class SettingService : ISettingService
{
    private readonly SettingRegistry _registry;

    private readonly ISettingStore _store;

    private readonly SettingCache _cache;

    private readonly ICaller _caller;

    private readonly TimeProvider _clock;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="registry">Every setting of the application.</param>
    /// <param name="store">Reads and changes the stored values.</param>
    /// <param name="cache">The instance's cache of the stored values, emptied by a change.</param>
    /// <param name="caller">Who makes a change.</param>
    /// <param name="clock">Tells when a change is made.</param>
    public SettingService
    (
        SettingRegistry registry,
        ISettingStore store,
        SettingCache cache,
        ICaller caller,
        TimeProvider clock
    )
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(clock);

        _registry = registry;
        _store = store;
        _cache = cache;
        _caller = caller;
        _clock = clock;
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<SettingResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var stored = await StoredAsync(cancellationToken).ConfigureAwait(false);

        return _registry
            .All
            .Select(entry => ResponseOf(entry, stored.GetValueOrDefault(entry.Key.Name)))
            .ToList();
    }



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// <see cref="SettingErrors.NotFound"/>: no setting has the name.
    /// </exception>
    public async Task<SettingResponse> GetAsync(string key, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(key);

        var entry = Find(key);

        var stored = await StoredAsync(cancellationToken).ConfigureAwait(false);

        return ResponseOf(entry, stored.GetValueOrDefault(key));
    }



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// <see cref="SettingErrors.NotFound"/>: no setting has the name.
    /// <see cref="SettingErrors.ValueInvalid"/>: the value is not one of the setting's type, or its
    /// validator refuses it.
    /// <see cref="GeneralErrors.NotSignedIn"/>: nobody is signed in to make the change.
    /// <see cref="PreconditionErrors.Failed"/>: the setting is no longer at <paramref name="version"/>.
    /// </exception>
    public async Task<SettingResponse> SetAsync
    (
        string key,
        long version,
        SetSettingRequest request,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(request);

        var entry = Find(key);

        if (entry.Problem(request.Value) is { } problem)
        {
            throw new ErrorCodeException(SettingErrors.ValueInvalid, key, problem);
        }

        var person = _caller.PersonId
            ?? throw new ErrorCodeException(GeneralErrors.NotSignedIn);

        var saved = await _store
            .SaveAsync(key, version, request.Value, person, _clock.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);

        if (!saved)
        {
            throw new ErrorCodeException(PreconditionErrors.Failed);
        }

        // This instance's readers see the change at once; the others at their next probe.
        _cache.Invalidate();

        return await GetAsync(key, cancellationToken).ConfigureAwait(false);
    }



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// <see cref="SettingErrors.NotFound"/>: no setting has the name.
    /// <see cref="PreconditionErrors.Failed"/>: the setting is no longer at <paramref name="version"/>.
    /// </exception>
    public async Task ResetAsync
    (
        string key,
        long version,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(key);

        Find(key);

        var removed = await _store
            .RemoveAsync(key, version, cancellationToken)
            .ConfigureAwait(false);

        if (!removed)
        {
            throw new ErrorCodeException(PreconditionErrors.Failed);
        }

        _cache.Invalidate();
    }



    private SettingEntry Find(string key)
    {
        return _registry.Find(key)
            ?? throw new ErrorCodeException(SettingErrors.NotFound, key);
    }



    private async Task<Dictionary<string, StoredSetting>> StoredAsync(CancellationToken cancellationToken)
    {
        var rows = await _store
            .ReadStoredAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows.ToDictionary(row => row.Key, StringComparer.Ordinal);
    }



    /// <summary>
    /// The setting as the Settings page shows it. A setting with no stored value has its default,
    /// version 0 and nobody who changed it.
    /// </summary>
    private static SettingResponse ResponseOf(SettingEntry entry, StoredSetting? stored)
    {
        var key = entry.Key;

        return new SettingResponse
        (
            key.Name,
            entry.TypeName,
            entry.DefaultText,
            key.Description,
            stored?.Value ?? entry.DefaultText,
            stored?.Version ?? 0,
            key.RequiresRestart,
            stored?.UpdatedUtc,
            stored?.UpdatedBy
        );
    }
}
