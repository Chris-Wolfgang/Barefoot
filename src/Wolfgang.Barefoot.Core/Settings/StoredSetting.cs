namespace Wolfgang.Barefoot.Core.Settings;

/// <summary>
/// The stored value of one setting as the Settings page shows it (ADR 0011 §2; ADR 0017 §3): the
/// text, its version and who last changed it.
/// </summary>
/// <param name="Key">The setting's name.</param>
/// <param name="Value">The value as stored text.</param>
/// <param name="Version">The row's version, which is the setting's ETag.</param>
/// <param name="UpdatedUtc">When the value was last changed.</param>
/// <param name="UpdatedBy">The display name of the person who last changed it.</param>
public sealed record StoredSetting
(
    string Key,
    string Value,
    long Version,
    DateTimeOffset UpdatedUtc,
    string UpdatedBy
);
