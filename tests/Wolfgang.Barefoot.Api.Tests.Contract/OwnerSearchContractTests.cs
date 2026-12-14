using System.Net;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Searches;
using Terms = Wolfgang.Barefoot.Core.Users.Terms;

namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// A search made for another person (<c>createUserSearch</c>) and the list narrowed to one owner,
/// through the real <see cref="Wolfgang.Barefoot.ApiClient.ApiClient"/> to the real host and a database (ADR 0010 §5).
/// </summary>
public sealed class OwnerSearchContractTests
{
    private static readonly Guid Pat = new("6f7a8b9c-0d1e-4f2a-b3c4-d5e6f7a8b9c0");



    [Fact]
    public async Task CreateAsync_when_given_an_owner_who_accepted_the_terms_makes_the_search_theirs()
    {
        await using var host = await ContractHost.StartAsync();
        await AddPatAsync(host, Terms.CurrentVersion);
        var client = host.Client();

        var created = await client.Searches.CreateAsync(SearchContractTests.Winter, Pat, CancellationToken.None);

        Assert.Equal(Pat, created.OwnerId);
    }



    [Fact]
    public async Task ListAsync_when_narrowed_to_one_owner_gives_only_their_searches()
    {
        await using var host = await ContractHost.StartAsync();
        await AddPatAsync(host, Terms.CurrentVersion);
        var client = host.Client();
        var pats = await client.Searches.CreateAsync(SearchContractTests.Winter, Pat, CancellationToken.None);
        await client.Searches.CreateAsync(SearchContractTests.Winter, ownerId: null, CancellationToken.None);

        var page = await client.Searches.ListAsync(new SearchFilter(OwnerId: Pat), new PageRequest(), CancellationToken.None);

        Assert.Equal(pats.Id, Assert.Single(page.Items).Id);
    }



    [Fact]
    public async Task CreateAsync_when_the_owner_has_not_accepted_the_terms_throws_owner_cannot_own()
    {
        await using var host = await ContractHost.StartAsync();
        await AddPatAsync(host, terms: null);
        var client = host.Client();

        var failure = await Assert.ThrowsAsync<ApiCallException>(() => client.Searches.CreateAsync(SearchContractTests.Winter, Pat, CancellationToken.None));

        Assert.Equal(SearchStateErrors.OwnerCannotOwn.Name, failure.Problem?.Code);
    }



    [Fact]
    public async Task CreateAsync_when_no_person_has_the_owner_id_throws_404()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        var failure = await Assert.ThrowsAsync<ApiCallException>(() => client.Searches.CreateAsync(SearchContractTests.Winter, Pat, CancellationToken.None));

        Assert.Equal(HttpStatusCode.NotFound, failure.Status);
    }



    private static Task AddPatAsync(ContractHost host, int? terms)
    {
        return host.ChangeDatabaseAsync
        (
            context => context.AppUsers.Add
            (
                new AppUser
                {
                    Oid = Pat,
                    DisplayName = "Pat Example",
                    Email = "pat@example.test",
                    DisclaimerVersionAccepted = terms,
                }
            )
        );
    }
}
