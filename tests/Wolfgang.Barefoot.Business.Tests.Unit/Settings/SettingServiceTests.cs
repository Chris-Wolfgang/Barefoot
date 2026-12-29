using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.Business.Settings;
using Wolfgang.Barefoot.Contracts.Settings;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Settings;

/// <summary>
/// The settings registry as an Admin reads and changes it (ADR 0011 §2 and §5).
/// </summary>
public sealed class SettingServiceTests : IDisposable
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

    private static readonly SettingRegistry Registry = new([SettingEntry.For(Sender), SettingEntry.For(Lease)]);

    private readonly SettingCache _cache = new();

    private readonly TestCaller _caller = new() { PersonId = Guid.NewGuid() };

    private readonly FakeTimeProvider _clock = TestClock.Create();

    private readonly SettingService _service;



    public SettingServiceTests()
    {
        _service = new SettingService(Registry, _store, _cache, _caller, _clock);
    }



    public void Dispose()
    {
        _cache.Dispose();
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
    public async Task SetAsync_when_nothing_is_stored_and_the_version_is_0_stores_the_value_at_version_1()
    {
        var setting = await _service.SetAsync("sample.lease_seconds", 0, new SetSettingRequest("120"), CancellationToken.None);

        Assert.Equal
        (
            new SettingResponse("sample.lease_seconds", "integer", "300", "How long a sample lease lasts.", "120", 1, false, _clock.GetUtcNow(), _caller.PersonId.ToString()),
            setting
        );
    }



    [Fact]
    public async Task SetAsync_when_the_version_is_the_stored_one_stores_the_value_at_the_next_version()
    {
        _store.Set("sample.lease_seconds", "120", Noon);

        var setting = await _service.SetAsync("sample.lease_seconds", 1, new SetSettingRequest("90"), CancellationToken.None);

        Assert.Equal("90", setting.Value);
        Assert.Equal(2, setting.Version);
    }



    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task SetAsync_when_the_setting_moved_on_throws_precondition_failed_and_stores_nothing(long version)
    {
        _store.Set("sample.lease_seconds", "120", Noon);

        var thrown = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.SetAsync("sample.lease_seconds", version, new SetSettingRequest("90"), CancellationToken.None)
        );

        Assert.Same(PreconditionErrors.Failed, thrown.Code);
        Assert.Equal("120", (await _store.ReadAllAsync(CancellationToken.None))["sample.lease_seconds"]);
    }



    [Theory]
    [InlineData("59", "The value of sample.lease_seconds is refused. A lease lasts at least 60 seconds.")]
    [InlineData("soon", "The value of sample.lease_seconds is refused. 'soon' is not a valid integer.")]
    public async Task SetAsync_when_the_value_is_refused_throws_value_invalid_and_stores_nothing(string value, string message)
    {
        var thrown = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.SetAsync("sample.lease_seconds", 0, new SetSettingRequest(value), CancellationToken.None)
        );

        Assert.Same(SettingErrors.ValueInvalid, thrown.Code);
        Assert.Equal(message, thrown.Message);
        Assert.Empty(await _store.ReadStoredAsync(CancellationToken.None));
    }



    [Fact]
    public async Task SetAsync_when_no_setting_has_the_name_throws_not_found()
    {
        var thrown = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.SetAsync("sample.unknown", 0, new SetSettingRequest("1"), CancellationToken.None)
        );

        Assert.Same(SettingErrors.NotFound, thrown.Code);
    }



    [Fact]
    public async Task SetAsync_when_nobody_is_signed_in_throws_not_signed_in_and_stores_nothing()
    {
        _caller.PersonId = null;

        var thrown = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.SetAsync("sample.sender", 0, new SetSettingRequest("Pat"), CancellationToken.None)
        );

        Assert.Same(GeneralErrors.NotSignedIn, thrown.Code);
        Assert.Empty(await _store.ReadStoredAsync(CancellationToken.None));
    }



    [Fact]
    public async Task SetAsync_when_the_value_is_stored_is_read_at_once_through_the_instance_cache()
    {
        var reader = new CachedSettings(_cache, _store, _clock);
        Assert.Equal(300, await reader.GetAsync(Lease, CancellationToken.None));

        await _service.SetAsync("sample.lease_seconds", 0, new SetSettingRequest("120"), CancellationToken.None);

        // No time has passed, so only the emptied cache can make the reader see the change.
        Assert.Equal(120, await reader.GetAsync(Lease, CancellationToken.None));
    }



    [Fact]
    public async Task SetAsync_when_the_setting_moved_on_leaves_the_instance_cache_as_it_was()
    {
        var reader = new CachedSettings(_cache, _store, _clock);
        await reader.GetAsync(Lease, CancellationToken.None);
        var reads = _store.ReadCount;

        await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.SetAsync("sample.lease_seconds", 3, new SetSettingRequest("120"), CancellationToken.None)
        );
        await reader.GetAsync(Lease, CancellationToken.None);

        Assert.Equal(reads, _store.ReadCount);
    }



    [Fact]
    public async Task SetAsync_when_given_no_key_or_request_throws()
    {
        Assert.Equal("key", (await Assert.ThrowsAsync<ArgumentNullException>(() => _service.SetAsync(null!, 0, new SetSettingRequest("1"), CancellationToken.None))).ParamName);
        Assert.Equal("request", (await Assert.ThrowsAsync<ArgumentNullException>(() => _service.SetAsync("sample.sender", 0, null!, CancellationToken.None))).ParamName);
    }



    [Fact]
    public async Task ResetAsync_when_the_version_is_the_stored_one_returns_the_setting_to_its_default_at_once()
    {
        var reader = new CachedSettings(_cache, _store, _clock);
        _store.Set("sample.lease_seconds", "120", Noon);
        Assert.Equal(120, await reader.GetAsync(Lease, CancellationToken.None));

        await _service.ResetAsync("sample.lease_seconds", 1, CancellationToken.None);

        Assert.Equal(300, await reader.GetAsync(Lease, CancellationToken.None));
        Assert.Equal(0, (await _service.GetAsync("sample.lease_seconds", CancellationToken.None)).Version);
    }



    [Fact]
    public async Task ResetAsync_when_the_setting_moved_on_throws_precondition_failed()
    {
        _store.Set("sample.lease_seconds", "120", Noon);

        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.ResetAsync("sample.lease_seconds", 0, CancellationToken.None));

        Assert.Same(PreconditionErrors.Failed, thrown.Code);
        Assert.Single(await _store.ReadStoredAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ResetAsync_when_no_setting_has_the_name_throws_not_found()
    {
        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.ResetAsync("sample.unknown", 0, CancellationToken.None));

        Assert.Same(SettingErrors.NotFound, thrown.Code);
    }



    [Fact]
    public async Task ResetAsync_when_given_no_key_throws()
    {
        var exception = await Assert.ThrowsAsync<ArgumentNullException>(() => _service.ResetAsync(null!, 0, CancellationToken.None));

        Assert.Equal("key", exception.ParamName);
    }



    [Fact]
    public void Constructor_when_given_no_registry_throws()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new SettingService(null!, _store, _cache, _caller, _clock));

        Assert.Equal("registry", exception.ParamName);
    }



    [Fact]
    public void Constructor_when_given_no_store_throws()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new SettingService(Registry, null!, _cache, _caller, _clock));

        Assert.Equal("store", exception.ParamName);
    }



    [Fact]
    public void Constructor_when_given_no_cache_throws()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new SettingService(Registry, _store, null!, _caller, _clock));

        Assert.Equal("cache", exception.ParamName);
    }



    [Fact]
    public void Constructor_when_given_no_caller_throws()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new SettingService(Registry, _store, _cache, null!, _clock));

        Assert.Equal("caller", exception.ParamName);
    }



    [Fact]
    public void Constructor_when_given_no_clock_throws()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new SettingService(Registry, _store, _cache, _caller, null!));

        Assert.Equal("clock", exception.ParamName);
    }
}
