using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemorySettingStoreTests
{
    private static readonly DateTimeOffset Noon = TestClock.DefaultStart;



    [Fact]
    public async Task ProbeAsync_when_nothing_is_stored_reports_no_rows_and_no_change()
    {
        var store = new InMemorySettingStore();

        Assert.Equal(new SettingGeneration(0, null), await store.ProbeAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ProbeAsync_when_values_are_stored_reports_their_number_and_the_newest_change()
    {
        var store = new InMemorySettingStore();
        store.Set("a.one", "1", Noon.AddMinutes(5));
        store.Set("a.two", "2", Noon);

        Assert.Equal(new SettingGeneration(2, Noon.AddMinutes(5)), await store.ProbeAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ReadAllAsync_when_values_are_stored_gives_each_by_name()
    {
        var store = new InMemorySettingStore();
        store.Set("a.one", "1", Noon);
        store.Set("a.two", "2", Noon);
        store.Set("a.one", "changed", Noon.AddMinutes(1));

        var values = await store.ReadAllAsync(CancellationToken.None);

        Assert.Equal(2, values.Count);
        Assert.Equal("changed", values["a.one"]);
        Assert.Equal("2", values["a.two"]);
    }



    [Fact]
    public async Task ReadAllAsync_when_called_gives_a_copy_that_a_later_change_does_not_touch()
    {
        var store = new InMemorySettingStore();
        store.Set("a.one", "1", Noon);

        var values = await store.ReadAllAsync(CancellationToken.None);
        store.Set("a.one", "2", Noon);
        store.Set("a.two", "2", Noon);

        Assert.Equal("1", Assert.Single(values).Value);
    }



    [Fact]
    public async Task Reset_when_a_value_is_stored_removes_it()
    {
        var store = new InMemorySettingStore();
        store.Set("a.one", "1", Noon);
        store.Set("a.two", "2", Noon.AddMinutes(1));

        store.Reset("a.two");
        store.Reset("a.never");

        Assert.Equal(new SettingGeneration(1, Noon), await store.ProbeAsync(CancellationToken.None));
        Assert.Equal(["a.one"], (await store.ReadAllAsync(CancellationToken.None)).Keys);
    }



    [Fact]
    public async Task ProbeCount_when_the_store_is_asked_counts_each_call_and_so_does_ReadCount()
    {
        var store = new InMemorySettingStore();

        await store.ProbeAsync(CancellationToken.None);
        await store.ProbeAsync(CancellationToken.None);
        await store.ReadAllAsync(CancellationToken.None);

        Assert.Equal(2, store.ProbeCount);
        Assert.Equal(1, store.ReadCount);
    }



    [Fact]
    public async Task ProbeAsync_when_cancelled_throws_and_counts_nothing_and_so_does_ReadAllAsync()
    {
        var store = new InMemorySettingStore();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => store.ProbeAsync(cancellation.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => store.ReadAllAsync(cancellation.Token));

        Assert.Equal(0, store.ProbeCount);
        Assert.Equal(0, store.ReadCount);
    }



    [Fact]
    public void Set_when_given_no_name_throws()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new InMemorySettingStore().Set(null!, "1", Noon));

        Assert.Equal("name", exception.ParamName);
    }



    [Fact]
    public void Set_when_given_no_value_throws()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new InMemorySettingStore().Set("a.one", null!, Noon));

        Assert.Equal("value", exception.ParamName);
    }



    [Fact]
    public void Reset_when_given_no_name_throws()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new InMemorySettingStore().Reset(null!));

        Assert.Equal("name", exception.ParamName);
    }



    [Fact]
    public void Set_when_given_no_updater_throws()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new InMemorySettingStore().Set("a.one", "1", Noon, null!));

        Assert.Equal("updatedBy", exception.ParamName);
    }



    [Fact]
    public async Task ReadStoredAsync_when_values_are_set_gives_each_row_with_its_version_and_updater()
    {
        var store = new InMemorySettingStore();
        store.Set("a.one", "1", Noon);
        store.Set("a.one", "2", Noon.AddMinutes(1), "Pat");
        store.Set("a.two", "x", Noon);

        var rows = await store.ReadStoredAsync(CancellationToken.None);

        Assert.Equal
        (
            [
                new StoredSetting("a.one", "2", 2, Noon.AddMinutes(1), "Pat"),
                new StoredSetting("a.two", "x", 1, Noon, InMemorySettingStore.DefaultUpdatedBy),
            ],
            rows.OrderBy(row => row.Key, StringComparer.Ordinal)
        );
    }



    [Fact]
    public async Task ReadStoredAsync_when_cancelled_throws()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => new InMemorySettingStore().ReadStoredAsync(cancellation.Token));
    }



    [Fact]
    public async Task SaveAsync_when_the_version_is_the_stored_one_stores_the_value_at_the_next_version()
    {
        var store = new InMemorySettingStore();
        var person = Guid.NewGuid();

        Assert.True(await store.SaveAsync("a.one", 0, "1", person, Noon, CancellationToken.None));
        Assert.True(await store.SaveAsync("a.one", 1, "2", person, Noon.AddMinutes(1), CancellationToken.None));

        Assert.Equal
        (
            [new StoredSetting("a.one", "2", 2, Noon.AddMinutes(1), person.ToString())],
            await store.ReadStoredAsync(CancellationToken.None)
        );
    }



    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task SaveAsync_when_the_version_is_not_the_stored_one_stores_nothing(long version)
    {
        var store = new InMemorySettingStore();
        store.Set("a.one", "1", Noon);

        Assert.False(await store.SaveAsync("a.one", version, "2", Guid.NewGuid(), Noon, CancellationToken.None));
        Assert.Equal("1", (await store.ReadAllAsync(CancellationToken.None))["a.one"]);
    }



    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task RemoveAsync_when_nothing_is_stored_succeeds_only_at_version_0(long version, bool expected)
    {
        Assert.Equal(expected, await new InMemorySettingStore().RemoveAsync("a.one", version, CancellationToken.None));
    }



    [Fact]
    public async Task RemoveAsync_when_the_version_is_the_stored_one_removes_the_value()
    {
        var store = new InMemorySettingStore();
        store.Set("a.one", "1", Noon);

        Assert.False(await store.RemoveAsync("a.one", 2, CancellationToken.None));
        Assert.True(await store.RemoveAsync("a.one", 1, CancellationToken.None));
        Assert.Empty(await store.ReadAllAsync(CancellationToken.None));
    }



    [Fact]
    public async Task SaveAsync_when_cancelled_throws_and_so_does_RemoveAsync()
    {
        var store = new InMemorySettingStore();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => store.SaveAsync("a.one", 0, "1", Guid.Empty, Noon, cancellation.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => store.RemoveAsync("a.one", 0, cancellation.Token));
    }



    [Fact]
    public async Task SaveAsync_when_given_no_key_or_value_throws_and_RemoveAsync_with_no_key()
    {
        var store = new InMemorySettingStore();

        Assert.Equal("key", (await Assert.ThrowsAsync<ArgumentNullException>(() => store.SaveAsync(null!, 0, "1", Guid.Empty, Noon, CancellationToken.None))).ParamName);
        Assert.Equal("value", (await Assert.ThrowsAsync<ArgumentNullException>(() => store.SaveAsync("a.one", 0, null!, Guid.Empty, Noon, CancellationToken.None))).ParamName);
        Assert.Equal("key", (await Assert.ThrowsAsync<ArgumentNullException>(() => store.RemoveAsync(null!, 0, CancellationToken.None))).ParamName);
    }



    [Fact]
    public async Task ProbeAsync_when_WhileProbing_is_set_runs_it_and_answers_what_was_stored_before_it()
    {
        var store = new InMemorySettingStore();
        store.Set("a.one", "1", Noon);
        var held = 0;
        store.WhileProbing = () =>
        {
            held++;
            store.Set("a.two", "2", Noon.AddMinutes(5));
            return Task.CompletedTask;
        };

        var generation = await store.ProbeAsync(CancellationToken.None);

        Assert.Equal(1, held);
        Assert.Equal(new SettingGeneration(1, Noon), generation);
    }



    [Fact]
    public async Task ReadAllAsync_when_WhileReading_is_set_runs_it_and_gives_what_was_stored_before_it()
    {
        var store = new InMemorySettingStore();
        store.Set("a.one", "1", Noon);
        var held = 0;
        store.WhileReading = () =>
        {
            held++;
            store.Set("a.one", "2", Noon.AddMinutes(5));
            return Task.CompletedTask;
        };

        var values = await store.ReadAllAsync(CancellationToken.None);

        Assert.Equal(1, held);
        Assert.Equal("1", values["a.one"]);
    }
}
