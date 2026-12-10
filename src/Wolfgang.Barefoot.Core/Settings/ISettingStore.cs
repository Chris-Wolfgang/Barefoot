namespace Wolfgang.Barefoot.Core.Settings;

/// <summary>
/// The stored settings: as the reader needs them (ADR 0011 §4), every value at once and a cheap
/// question that tells whether any row changed since; and as the Settings page shows them (§2),
/// with each row's version and who last changed it; and the Admin's change of a value (§5).
/// </summary>
public interface ISettingStore
{
    /// <summary>
    /// How many values are stored and when the newest was changed.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<SettingGeneration> ProbeAsync(CancellationToken cancellationToken);



    /// <summary>
    /// Every stored value as text, by the setting's name. A setting nobody has changed is not in it.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<IReadOnlyDictionary<string, string>> ReadAllAsync(CancellationToken cancellationToken);



    /// <summary>
    /// Every stored row, with its version and the display name of the person who last changed it.
    /// A setting nobody has changed is not in it.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<IReadOnlyList<StoredSetting>> ReadStoredAsync(CancellationToken cancellationToken);



    /// <summary>
    /// Stores <paramref name="value"/> for the setting called <paramref name="key"/>, if the setting
    /// is still at <paramref name="version"/>. Version 0 means no value is stored: the row is
    /// inserted at version 1. Otherwise the row's version goes up by one.
    /// </summary>
    /// <param name="key">The setting's name.</param>
    /// <param name="version">The version the caller read; 0 for a setting with no stored value.</param>
    /// <param name="value">The value as text, already checked against the setting.</param>
    /// <param name="updatedBy">The person who makes the change.</param>
    /// <param name="updatedUtc">When the change is made.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// <see langword="false"/> when the setting is not at <paramref name="version"/>, or someone else
    /// changed it between the check and the save; nothing is stored then.
    /// </returns>
    Task<bool> SaveAsync
    (
        string key,
        long version,
        string value,
        Guid updatedBy,
        DateTimeOffset updatedUtc,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// Removes the stored value of the setting called <paramref name="key"/>, if the setting is still
    /// at <paramref name="version"/>, which returns it to its default. A setting with no stored value
    /// is at version 0 and has nothing to remove.
    /// </summary>
    /// <param name="key">The setting's name.</param>
    /// <param name="version">The version the caller read.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// <see langword="false"/> when the setting is not at <paramref name="version"/>, or someone else
    /// changed it between the check and the delete; nothing is removed then.
    /// </returns>
    Task<bool> RemoveAsync
    (
        string key,
        long version,
        CancellationToken cancellationToken
    );
}
