using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class OvertakenSettingsTests
{
    private static readonly SettingKey<int> Lease = new("sample.lease_seconds", 300, "How long a sample lease lasts.");



    [Fact]
    public async Task GetAsync_when_read_twice_runs_the_other_call_before_each_read_and_gives_the_default()
    {
        var order = new List<string>();
        var settings = new OvertakenSettings
        (
            () =>
            {
                order.Add("meanwhile");

                return Task.CompletedTask;
            }
        );

        order.Add($"read {await settings.GetAsync(Lease, CancellationToken.None)}");
        order.Add($"read {await settings.GetAsync(Lease, CancellationToken.None)}");

        Assert.Equal(["meanwhile", "read 300", "meanwhile", "read 300"], order);
    }
}
