using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// <see cref="InMemorySettings"/> that first run what another call does meanwhile: for tests of a
/// service that reads a setting between its read of a row and its write of it.
/// </summary>
/// <param name="meanwhile">What another call does before each read of a setting.</param>
public sealed class OvertakenSettings(Func<Task> meanwhile) : ISettings
{
    private readonly InMemorySettings _settings = new();



    /// <inheritdoc />
    public async ValueTask<T> GetAsync<T>(SettingKey<T> key, CancellationToken cancellationToken)
        where T : notnull
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await meanwhile().ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        return await _settings
            .GetAsync(key, cancellationToken)
            .ConfigureAwait(false);
    }
}
