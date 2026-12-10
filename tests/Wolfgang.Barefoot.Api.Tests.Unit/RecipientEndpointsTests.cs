using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

public sealed class RecipientEndpointsTests
{
    private static readonly Guid Owner = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid Someone = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly InMemoryRecipientStore _store = new();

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
        return new RecipientBook(_store, new InMemorySettings(), new InMemoryUserStore());
    }
}
