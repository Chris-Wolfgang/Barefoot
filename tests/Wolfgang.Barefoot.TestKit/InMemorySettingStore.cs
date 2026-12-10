using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// The stored settings held in memory, for tests of code that reads settings. It counts how often
/// it is asked, so a test can tell a read from the cache from a read of the store.
/// </summary>
public sealed class InMemorySettingStore : ISettingStore
{
    /// <summary>Who a stored value was changed by when a test does not say.</summary>
    public const string DefaultUpdatedBy = "Test Admin";

    private readonly Dictionary<string, StoredSetting> _rows = new(StringComparer.Ordinal);



    /// <summary>How often <see cref="ProbeAsync"/> was called.</summary>
    public int ProbeCount { get; private set; }



    /// <summary>How often <see cref="ReadAllAsync"/> was called.</summary>
    public int ReadCount { get; private set; }



    /// <summary>
    /// Runs while <see cref="ProbeAsync"/> is answering, after it was counted. A test uses it to hold
    /// a probe open while something else happens.
    /// </summary>
    public Func<Task>? WhileProbing { get; set; }



    /// <summary>
    /// Runs while <see cref="ReadAllAsync"/> is answering, after the values it will give were taken.
    /// A test uses it to change a setting while a read is on its way.
    /// </summary>
    public Func<Task>? WhileReading { get; set; }



    /// <summary>
    /// Stores <paramref name="value"/> for the setting called <paramref name="name"/>, as changed at
    /// <paramref name="updatedUtc"/> by <paramref name="updatedBy"/>. The row's version goes up by
    /// one; a first value is version 1.
    /// </summary>
    /// <param name="name">The setting's name.</param>
    /// <param name="value">The value as stored text.</param>
    /// <param name="updatedUtc">When the value was changed.</param>
    /// <param name="updatedBy">The display name of the person who changed it.</param>
    public void Set
    (
        string name,
        string value,
        DateTimeOffset updatedUtc,
        string updatedBy = DefaultUpdatedBy
    )
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(updatedBy);

        var version = _rows.TryGetValue(name, out var before)
            ? before.Version + 1
            : 1;

        _rows[name] = new StoredSetting(name, value, version, updatedUtc, updatedBy);
    }



    /// <summary>
    /// Removes the stored value of the setting called <paramref name="name"/>, which returns it to
    /// its default.
    /// </summary>
    /// <param name="name">The setting's name.</param>
    public void Reset(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        _rows.Remove(name);
    }



    /// <inheritdoc />
    public async Task<SettingGeneration> ProbeAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ProbeCount++;

        DateTimeOffset? newest = _rows.Count == 0
            ? null
            : _rows.Values.Max(row => row.UpdatedUtc);
        var generation = new SettingGeneration(_rows.Count, newest);

        if (WhileProbing is { } hold)
        {
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            await hold().ConfigureAwait(false);
        }

        return generation;
    }



    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, string>> ReadAllAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ReadCount++;

        IReadOnlyDictionary<string, string> values = _rows.ToDictionary
        (
            row => row.Key,
            row => row.Value.Value,
            StringComparer.Ordinal
        );

        if (WhileReading is { } hold)
        {
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            await hold().ConfigureAwait(false);
        }

        return values;
    }



    /// <inheritdoc />
    public Task<IReadOnlyList<StoredSetting>> ReadStoredAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<StoredSetting> rows = _rows
            .Values
            .ToList();

        return Task.FromResult(rows);
    }



    /// <inheritdoc />
    /// <remarks>The person who makes the change is shown by their id, as text.</remarks>
    public Task<bool> SaveAsync
    (
        string key,
        long version,
        string value,
        Guid updatedBy,
        DateTimeOffset updatedUtc,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Statement : without it the store throws the same ArgumentNullException, naming key, from the dictionary.
        ArgumentNullException.ThrowIfNull(key);
        // Stryker disable once Statement : without it the store throws the same ArgumentNullException, naming value, from Set.
        ArgumentNullException.ThrowIfNull(value);
        cancellationToken.ThrowIfCancellationRequested();

        if (VersionOf(key) != version)
        {
            return Task.FromResult(false);
        }

        Set(key, value, updatedUtc, updatedBy.ToString());

        return Task.FromResult(true);
    }



    /// <inheritdoc />
    public Task<bool> RemoveAsync
    (
        string key,
        long version,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Statement : without it the store throws the same ArgumentNullException, naming key, from the dictionary.
        ArgumentNullException.ThrowIfNull(key);
        cancellationToken.ThrowIfCancellationRequested();

        if (VersionOf(key) != version)
        {
            return Task.FromResult(false);
        }

        _rows.Remove(key);

        return Task.FromResult(true);
    }



    private long VersionOf(string key)
    {
        return _rows.TryGetValue(key, out var row)
            ? row.Version
            : 0;
    }
}
