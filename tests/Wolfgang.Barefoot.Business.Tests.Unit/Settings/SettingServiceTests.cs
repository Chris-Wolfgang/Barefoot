using Wolfgang.Barefoot.Business.Settings;
using Wolfgang.Barefoot.Contracts.Settings;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Settings;

/// <summary>
/// The settings registry as an Admin reads it (ADR 0011 §2).
/// </summary>
public sealed class SettingServiceTests
{
    private static readonly DateTimeOffset Noon = TestClock.DefaultStart;

    private static readonly SettingKey<int> Lease = new
    (
        "sample.lease_seconds",
        300,
        "How long a sample lease lasts.",
        value => value >= 60 ? null : "A lease lasts at least 60 seconds."
    );

    private static readonly SettingKey<string> Sender = new("sample.sender", "Barefoot", "Who a sample is from.", requiresRestart: true);

    private readonly InMemorySettingStore _store = new();

    private readonly SettingService _service;



    public SettingServiceTests()
    {
        _service = new SettingService(new SettingRegistry([SettingEntry.For(Sender), SettingEntry.For(Lease)]), _store);
    }



    [Fact]
    public async Task ListAsync_when_nothing_is_stored_gives_every_setting_at_its_default_and_version_0()
    {
        var all = await _service.ListAsync(CancellationToken.None);

        Assert.Equal
        (
            [
                new SettingResponse("sample.lease_seconds", "integer", "300", "How long a sample lease lasts.", "300", 0, false, null, null),
                new SettingResponse("sample.sender", "string", "Barefoot", "Who a sample is from.", "Barefoot", 0, true, null, null),
            ],
            all
        );
    }



    [Fact]
    public async Task ListAsync_when_a_value_is_stored_gives_it_with_its_version_and_who_changed_it()
    {
        _store.Set("sample.lease_seconds", "120", Noon);
        _store.Set("sample.lease_seconds", "90", Noon.AddMinutes(1), "Pat Example");

        var all = await _service.ListAsync(CancellationToken.None);

        Assert.Equal
        (
            new SettingResponse("sample.lease_seconds", "integer", "300", "How long a sample lease lasts.", "90", 2, false, Noon.AddMinutes(1), "Pat Example"),
            all[0]
        );
        Assert.Equal("Barefoot", all[1].Value);
    }



    [Fact]
    public async Task ListAsync_when_a_stored_row_names_no_setting_of_the_registry_leaves_it_out()
    {
        _store.Set("sample.gone", "1", Noon);

        var all = await _service.ListAsync(CancellationToken.None);

        Assert.Equal(["sample.lease_seconds", "sample.sender"], all.Select(setting => setting.Key));
    }



    [Fact]
    public async Task GetAsync_when_the_setting_has_a_stored_value_gives_it()
    {
        _store.Set("sample.sender", "Pat", Noon, "Pat Example");

        var setting = await _service.GetAsync("sample.sender", CancellationToken.None);

        Assert.Equal
        (
            new SettingResponse("sample.sender", "string", "Barefoot", "Who a sample is from.", "Pat", 1, true, Noon, "Pat Example"),
            setting
        );
    }



    [Fact]
    public async Task GetAsync_when_nothing_is_stored_gives_the_default_at_version_0()
    {
        _store.Set("sample.sender", "Pat", Noon);

        var setting = await _service.GetAsync("sample.lease_seconds", CancellationToken.None);

        Assert.Equal("300", setting.Value);
        Assert.Equal(0, setting.Version);
        Assert.Null(setting.UpdatedUtc);
        Assert.Null(setting.UpdatedBy);
    }



    [Theory]
    [InlineData("sample.unknown")]
    [InlineData("SAMPLE.SENDER")]
    public async Task GetAsync_when_no_setting_has_the_name_throws_not_found(string key)
    {
        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.GetAsync(key, CancellationToken.None));

        Assert.Same(SettingErrors.NotFound, thrown.Code);
        Assert.Equal($"There is no setting called '{key}'.", thrown.Message);
        Assert.Equal(0, _store.ReadCount);
    }



    [Fact]
    public async Task GetAsync_when_given_no_key_throws()
    {
        var exception = await Assert.ThrowsAsync<ArgumentNullException>(() => _service.GetAsync(null!, CancellationToken.None));

        Assert.Equal("key", exception.ParamName);
    }



    [Fact]
    public async Task ListAsync_when_cancelled_throws()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => _service.ListAsync(cancellation.Token));
    }



    [Fact]
    public async Task SetAsync_when_called_is_not_supported_yet()
    {
        var thrown = await Assert.ThrowsAsync<NotSupportedException>
        (
            () => _service.SetAsync("sample.sender", 0, new SetSettingRequest("Pat"), CancellationToken.None)
        );

        Assert.Contains("PUT /settings/{key}", thrown.Message, StringComparison.Ordinal);
    }



    [Fact]
    public async Task ResetAsync_when_called_is_not_supported_yet()
    {
        var thrown = await Assert.ThrowsAsync<NotSupportedException>(() => _service.ResetAsync("sample.sender", 0, CancellationToken.None));

        Assert.Contains("Resetting a setting", thrown.Message, StringComparison.Ordinal);
    }



    [Fact]
    public void Constructor_when_given_no_registry_throws()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new SettingService(null!, _store));

        Assert.Equal("registry", exception.ParamName);
    }



    [Fact]
    public void Constructor_when_given_no_store_throws()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new SettingService(new SettingRegistry([]), null!));

        Assert.Equal("store", exception.ParamName);
    }
}
