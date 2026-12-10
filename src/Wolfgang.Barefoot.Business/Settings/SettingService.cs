using Wolfgang.Barefoot.Contracts.Settings;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Business.Settings;

/// <summary>
/// The settings registry as an Admin reads it (ADR 0011 §2): each setting of the
/// <see cref="SettingRegistry"/> with its stored value, or its default when none is stored.
/// </summary>
public sealed class SettingService : ISettingService
{
    private readonly SettingRegistry _registry;

    private readonly ISettingStore _store;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="registry">Every setting of the application.</param>
    /// <param name="store">Reads the stored values.</param>
    public SettingService
    (
        SettingRegistry registry,
        ISettingStore store
    )
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(store);

        _registry = registry;
        _store = store;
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

        var entry = _registry.Find(key)
            ?? throw new ErrorCodeException(SettingErrors.NotFound, key);

        var stored = await StoredAsync(cancellationToken).ConfigureAwait(false);

        return ResponseOf(entry, stored.GetValueOrDefault(key));
    }



    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Always: changing a setting arrives with <c>PUT /settings/{key}</c>.</exception>
    public Task<SettingResponse> SetAsync
    (
        string key,
        long version,
        SetSettingRequest request,
        CancellationToken cancellationToken
    )
    {
        throw new NotSupportedException("Changing a setting arrives with PUT /settings/{key} (Barefoot#123).");
    }



    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Always: resetting a setting is not offered yet.</exception>
    public Task ResetAsync
    (
        string key,
        long version,
        CancellationToken cancellationToken
    )
    {
        throw new NotSupportedException("Resetting a setting is not offered yet (Barefoot#123).");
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
