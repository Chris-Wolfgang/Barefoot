using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

public sealed class RecipientEndpointsTests
{
    private static readonly Guid Owner = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid Someone = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly InMemoryRecipientStore _store = new();

    private readonly InMemoryUserStore _users = new();

    private readonly TestCaller _caller = new() { PersonId = Owner, Roles = [AppRoles.Viewer] };



    [Fact]
    public async Task MapRecipients_when_the_api_is_built_maps_the_list_of_the_callers_own_for_ReadOwn()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = EndpointAt(app, "GET", ApiHost.RoutePrefix + "/recipients");

        Assert.Equal(RecipientEndpoints.ListOwnOperationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal([RecipientEndpoints.Tag], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal
        (
            [PermissionPolicies.NameOf(Permissions.ReadOwn)],
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy)
        );
    }



    [Fact]
    public async Task ListOwnAsync_when_the_caller_has_recipients_answers_only_theirs()
    {
        await _store.AddAsync(new NewRecipient(Owner, "b@example.com", "B"), CancellationToken.None);
        await _store.AddAsync(new NewRecipient(Owner, "a@example.com", "A"), CancellationToken.None);
        await _store.AddAsync(new NewRecipient(Someone, "c@example.com", "C"), CancellationToken.None);

        var answer = await RecipientEndpoints.ListOwnAsync(Book(), _caller, CancellationToken.None);

        Assert.Equal
        (
            ["a@example.com", "b@example.com"],
            answer.Value!.Select(recipient => recipient.Address)
        );
    }



    [Fact]
    public async Task ListOwnAsync_when_the_caller_has_none_answers_an_empty_list()
    {
        await _store.AddAsync(new NewRecipient(Someone, "c@example.com", "C"), CancellationToken.None);

        var answer = await RecipientEndpoints.ListOwnAsync(Book(), _caller, CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, answer.StatusCode);
        Assert.Empty(answer.Value!);
    }



    [Fact]
    public async Task ListOwnAsync_when_the_caller_is_not_a_person_refuses_as_not_signed_in()
    {
        _caller.PersonId = null;

        var refusal = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => RecipientEndpoints.ListOwnAsync(Book(), _caller, CancellationToken.None)
        );

        Assert.Same(GeneralErrors.NotSignedIn, refusal.Code);
    }



    [Theory]
    [InlineData("GET", RecipientEndpoints.ListOfUserOperationId)]
    [InlineData("POST", RecipientEndpoints.CreateOperationId)]
    public async Task MapRecipients_when_the_api_is_built_maps_a_users_address_book_for_ManageAnyUser(string method, string operationId)
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = EndpointAt(app, method, ApiHost.RoutePrefix + "/users/{userId:guid}/recipients");

        Assert.Equal(operationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal([RecipientEndpoints.Tag], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal
        (
            [PermissionPolicies.NameOf(Permissions.ManageAnyUser)],
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy)
        );
    }



    [Fact]
    public async Task ListOfUserAsync_when_the_user_has_recipients_answers_only_theirs()
    {
        PutUser(Owner);
        await _store.AddAsync(new NewRecipient(Owner, "a@example.com", "A"), CancellationToken.None);
        await _store.AddAsync(new NewRecipient(Someone, "c@example.com", "C"), CancellationToken.None);

        var answer = await RecipientEndpoints.ListOfUserAsync(Owner, Book(), _users, CancellationToken.None);

        Assert.Equal(["a@example.com"], answer.Value!.Select(recipient => recipient.Address));
    }



    [Fact]
    public async Task ListOfUserAsync_when_nobody_has_signed_in_as_the_user_refuses_as_not_found()
    {
        var refusal = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => RecipientEndpoints.ListOfUserAsync(Owner, Book(), _users, CancellationToken.None)
        );

        Assert.Same(UserErrors.NotFound, refusal.Code);
        Assert.Equal($"There is no person {Owner}.", refusal.Message);
    }



    [Fact]
    public async Task CreateAsync_when_the_entry_is_good_answers_201_with_the_stored_recipient_and_the_address_book()
    {
        PutUser(Owner);

        var answer = await RecipientEndpoints.CreateAsync(Owner, new RecipientRequest("Lee@Example.com", "Lee"), Book(), _users, CancellationToken.None);

        Assert.Equal(StatusCodes.Status201Created, answer.StatusCode);
        Assert.Equal($"/api/v0/users/{Owner}/recipients", answer.Location);
        Assert.Equal("lee@example.com", answer.Value!.Address);
        Assert.Equal([answer.Value], await _store.ListAsync(Owner, CancellationToken.None));
    }



    [Fact]
    public async Task CreateAsync_when_the_owner_already_has_the_address_refuses_as_taken()
    {
        PutUser(Owner);
        await _store.AddAsync(new NewRecipient(Owner, "lee@example.com", "Lee"), CancellationToken.None);

        var refusal = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => RecipientEndpoints.CreateAsync(Owner, new RecipientRequest("lee@example.com", "Lee"), Book(), _users, CancellationToken.None)
        );

        Assert.Same(RecipientErrors.AddressTaken, refusal.Code);
    }



    [Fact]
    public async Task CreateAsync_when_nobody_has_signed_in_as_the_user_refuses_as_not_found_and_stores_nothing()
    {
        var refusal = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => RecipientEndpoints.CreateAsync(Owner, new RecipientRequest("lee@example.com", "Lee"), Book(), _users, CancellationToken.None)
        );

        Assert.Same(UserErrors.NotFound, refusal.Code);
        Assert.Empty(await _store.ListAsync(Owner, CancellationToken.None));
    }



    private static RouteEndpoint EndpointAt(IEndpointRouteBuilder app, string method, string route)
    {
        return app
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single
            (
                candidate => string.Equals(candidate.RoutePattern.RawText, route, StringComparison.Ordinal)
                    && candidate.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains(method, StringComparer.Ordinal)
            );
    }



    private RecipientBook Book()
    {
        return new RecipientBook(_store, new InMemorySettings(), _users);
    }



    private void PutUser(Guid oid)
    {
        _users.Put
        (
            new StoredUser
            {
                Oid = oid,
                DisplayName = "Pat Example",
                Email = "pat@example.com",
                Role = UserRole.Editor,
                LastSeenUtc = new DateTimeOffset(2026, 11, 3, 12, 0, 0, TimeSpan.Zero),
                DefaultAdultCount = 2,
                DefaultChildCount = 0,
                DefaultInfantCount = 0,
                Version = 1,
                ActiveSearchCount = 0,
            }
        );
    }
}
