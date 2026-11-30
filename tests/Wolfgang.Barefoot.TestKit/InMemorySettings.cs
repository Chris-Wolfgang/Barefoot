using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// Settings held in memory, for tests of code that reads them (ADR 0011, Consequences). A setting
/// nobody set has its default.
/// </summary>
public sealed class InMemorySettings : ISettings
{
    private readonly Dictionary<string, object> _values = new(StringComparer.Ordinal);



    /// <summary>
    /// Gives <paramref name="key"/> a value.
    /// </summary>
    /// <typeparam name="T">The type of the setting's value.</typeparam>
    /// <param name="key">The setting.</param>
    /// <param name="value">Its value from now on.</param>
    public void Set<T>(SettingKey<T> key, T value)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);

        _values[key.Name] = value;
    }



    /// <inheritdoc />
    public ValueTask<T> GetAsync<T>(SettingKey<T> key, CancellationToken cancellationToken)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(key);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(_values.TryGetValue(key.Name, out var value) ? (T)value : key.Default);
    }
}
