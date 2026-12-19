using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Business.Settings;

/// <summary>
/// The registry of every setting Barefoot reads (ADR 0011 §2 and §11). A key is added here with the
/// code that reads it.
/// </summary>
public static class BarefootSettings
{
    /// <summary>Every setting of the application.</summary>
    public static SettingRegistry Registry { get; } = new
    (
        [
            SettingEntry.For(DigestSettings.MaxRecipientsPerOwner),
            SettingEntry.For(DigestSettings.SenderDisplayName),
            SettingEntry.For(ResultSettings.FlightOptionsPageSize),
            SettingEntry.For(RunSettings.LeaseSeconds),
            SettingEntry.For(RunSettings.MaxActiveSearchesPerUser),
            SettingEntry.For(RunSettings.MinLeadDays),
            SettingEntry.For(RunSettings.PolitenessDelayMs),
            SettingEntry.For(RunSettings.PolitenessJitterMs),
            SettingEntry.For(RunSettings.SecondsPerLookupRuns),
            SettingEntry.For(VocabularySettings.StaleAfterRuns),
        ]
    );
}
