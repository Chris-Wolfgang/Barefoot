using System.Net;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Entities;
using Terms = Wolfgang.Barefoot.Core.Users.Terms;

namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// Every users operation, through the real <see cref="Wolfgang.Barefoot.ApiClient.ApiClient"/> to the real host and a
/// database (ADR 0010 §5). The local sign-in is the seeded Unassigned user.
/// </summary>
public sealed class UserContractTests
{
    /// <summary>A person besides the Unassigned user, whom no list gives.</summary>
    private static readonly Guid Pat = new("5e6f7a8b-9c0d-4e1f-a2b3-c4d5e6f7a8b9");



    [Fact]
    public async Task SignInAsync_when_the_caller_is_known_gives_the_same_person_as_GetCurrentAsync()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        var signedIn = await client.Users.SignInAsync(CancellationToken.None);
        var current = await client.Users.GetCurrentAsync(CancellationToken.None);

        Assert.Equal(AppUser.UnassignedOid, signedIn.Id);
        Assert.Equal((signedIn.Id, signedIn.Version), (current.Id, current.Version));
    }



    [Fact]
    public async Task AcceptDisclaimerAsync_when_given_the_current_terms_records_them()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        var accepted = await client.Users.AcceptDisclaimerAsync(new AcceptDisclaimerRequest(Terms.CurrentVersion), CancellationToken.None);

        Assert.Equal((Terms.CurrentVersion, true), (accepted.DisclaimerVersionAccepted, accepted.CanOwnSearch));
    }



    [Fact]
    public async Task UpdateProfileAsync_when_the_version_is_current_stores_the_defaults()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var current = await client.Users.GetCurrentAsync(CancellationToken.None);

        var updated = await client.Users.UpdateProfileAsync(current.Version, new UpdateProfileRequest("America/New_York", 3, 1), CancellationToken.None);

        Assert.Equal(("America/New_York", 3, 1), (updated.TimeZoneId, updated.DefaultAdultCount, updated.DefaultChildCount));
    }



    [Fact]
    public async Task UpdateProfileAsync_when_the_version_is_stale_throws_412_precondition_failed()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var current = await client.Users.GetCurrentAsync(CancellationToken.None);

        var failure = await Assert.ThrowsAsync<ApiCallException>(() => client.Users.UpdateProfileAsync(current.Version + 1, new UpdateProfileRequest(null, 2), CancellationToken.None));

        Assert.Equal((HttpStatusCode.PreconditionFailed, PreconditionErrors.Failed.Name), (failure.Status, failure.Problem?.Code));
    }



    [Fact]
    public async Task ListAsync_when_a_person_who_can_own_searches_is_found_gives_them_as_GetAsync_does()
    {
        await using var host = await ContractHost.StartAsync();
        await host.ChangeDatabaseAsync
        (
            context => context.AppUsers.Add
            (
                new AppUser
                {
                    Oid = Pat,
                    DisplayName = "Pat Example",
                    Email = "pat@example.test",
                    DisclaimerVersionAccepted = Terms.CurrentVersion,
                }
            )
        );
        var client = host.Client();

        var page = await client.Users.ListAsync(new UserFilter(Find: "pat ex", CanOwnSearchOnly: true), new PageRequest(), CancellationToken.None);
        var listed = Assert.Single(page.Items);
        var read = await client.Users.GetAsync(Pat, CancellationToken.None);

        Assert.Equal((Pat, listed.Version), (read.Id, read.Version));
    }



    [Fact]
    public async Task GetAsync_when_no_user_has_the_id_throws_404()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        var failure = await Assert.ThrowsAsync<ApiCallException>(() => client.Users.GetAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal(HttpStatusCode.NotFound, failure.Status);
    }



    [Fact]
    public async Task SignOutEverywhereAsync_when_the_version_is_current_moves_the_version_on()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var current = await client.Users.GetCurrentAsync(CancellationToken.None);

        var signedOut = await client.Users.SignOutEverywhereAsync(current.Id, current.Version, CancellationToken.None);

        Assert.True(signedOut.Version > current.Version);
    }
}
