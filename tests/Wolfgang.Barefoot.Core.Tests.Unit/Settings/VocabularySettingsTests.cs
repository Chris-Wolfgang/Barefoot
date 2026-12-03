using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Settings;

public sealed class VocabularySettingsTests
{
    [Fact]
    public void StaleAfterRuns_when_read_is_six_runs_and_refuses_less_than_one()
    {
        Assert.Equal("vocab.stale_after_runs", VocabularySettings.StaleAfterRuns.Name);
        Assert.Equal(6, VocabularySettings.StaleAfterRuns.Default);
        Assert.False(VocabularySettings.StaleAfterRuns.RequiresRestart);
        Assert.Equal("How many runs without a room-vocabulary value make the search editor grey it.", VocabularySettings.StaleAfterRuns.Description);
        Assert.Null(VocabularySettings.StaleAfterRuns.Validate(1));
        Assert.Equal("A value goes stale after at least 1 run.", VocabularySettings.StaleAfterRuns.Validate(0));
    }
}
