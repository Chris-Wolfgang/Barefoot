using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemorySettingsTests
{
    private static readonly SettingKey<int> Lease = new("sample.lease_seconds", 300, "How long a sample lease lasts.");

    private static readonly SettingKey<string> Sender = new("sample.sender", "Barefoot", "Who a sample is from.");

    private readonly InMemorySettings _settings = new();



    [Fact]
    public async Task GetAsync_when_nobody_set_the_setting_gives_its_default()
    {
        Assert.Equal(300, await _settings.GetAsync(Lease, CancellationToken.None));
        Assert.Equal("Barefoot", await _settings.GetAsync(Sender, CancellationToken.None));
    }



    [Fact]
    public async Task GetAsync_when_the_setting_was_set_gives_the_last_value_and_leaves_the_others()
    {
        _settings.Set(Lease, 60);
        _settings.Set(Lease, 90);

        Assert.Equal(90, await _settings.GetAsync(Lease, CancellationToken.None));
        Assert.Equal("Barefoot", await _settings.GetAsync(Sender, CancellationToken.None));
    }



    [Fact]
    public async Task GetAsync_when_the_key_is_null_or_the_call_is_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<ArgumentNullException>("key", async () => await _settings.GetAsync<int>(null!, CancellationToken.None));
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await _settings.GetAsync(Lease, cancelled.Token));
    }



    [Fact]
    public void Set_when_the_key_or_the_value_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("key", () => _settings.Set(null!, 1));
        Assert.Throws<ArgumentNullException>("value", () => _settings.Set(Sender, null!));
    }
}
