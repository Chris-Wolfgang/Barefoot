using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Settings;

/// <summary>
/// The settings of the room vocabularies (ADR 0011 §10).
/// </summary>
public static class VocabularySettings
{
    /// <summary>
    /// How many runs in a row must read results without a value before the search editor greys
    /// it (Barefoot#93). A value is never deleted.
    /// </summary>
    public static readonly SettingKey<int> StaleAfterRuns = new
    (
        "vocab.stale_after_runs",
        6,
        "How many runs without a room-vocabulary value make the search editor grey it.",
        value => value >= 1 ? null : "A value goes stale after at least 1 run."
    );
}
