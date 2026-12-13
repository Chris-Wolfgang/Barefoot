using System.Net;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts.Settings;
using Wolfgang.Barefoot.Core.Concurrency;

namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// Every settings operation, through the real <see cref="Wolfgang.Barefoot.ApiClient.ApiClient"/> to the real host and
/// a database (ADR 0010 §5).
/// </summary>
public sealed class SettingContractTests
{
    [Fact]
    public async Task ListAsync_when_nothing_was_changed_gives_every_setting_at_its_default()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        var settings = await client.Settings.ListAsync(CancellationToken.None);

        Assert.NotEmpty(settings);
        Assert.All(settings, setting => Assert.Equal((setting.Default, 0L), (setting.Value, setting.Version)));
    }



    [Fact]
    public async Task GetAsync_when_the_setting_exists_reads_what_the_list_gives()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var listed = (await client.Settings.ListAsync(CancellationToken.None))[0];

        var read = await client.Settings.GetAsync(listed.Key, CancellationToken.None);

        Assert.Equal(listed, read);
    }



    [Fact]
    public async Task SetAsync_when_the_version_is_current_stores_the_value_until_ResetAsync_removes_it()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var listed = (await client.Settings.ListAsync(CancellationToken.None))[0];

        var stored = await client.Settings.SetAsync(listed.Key, listed.Version, new SetSettingRequest(listed.Default), CancellationToken.None);
        await client.Settings.ResetAsync(listed.Key, stored.Version, CancellationToken.None);
        var reset = await client.Settings.GetAsync(listed.Key, CancellationToken.None);

        Assert.Equal((1L, false), (stored.Version, stored.UpdatedBy is null));
        Assert.Equal(listed, reset);
    }



    [Fact]
    public async Task SetAsync_when_the_version_is_stale_throws_412_precondition_failed()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var listed = (await client.Settings.ListAsync(CancellationToken.None))[0];

        var failure = await Assert.ThrowsAsync<ApiCallException>(() => client.Settings.SetAsync(listed.Key, listed.Version + 1, new SetSettingRequest(listed.Default), CancellationToken.None));

        Assert.Equal((HttpStatusCode.PreconditionFailed, PreconditionErrors.Failed.Name), (failure.Status, failure.Problem?.Code));
    }



    [Fact]
    public async Task GetAsync_when_no_setting_has_the_key_throws_404()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        var failure = await Assert.ThrowsAsync<ApiCallException>(() => client.Settings.GetAsync("No:Such/Setting", CancellationToken.None));

        Assert.Equal(HttpStatusCode.NotFound, failure.Status);
    }
}
