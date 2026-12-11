using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>PUT</c> and <c>DELETE /users/{userId}/recipients/{id}</c> change and remove a recipient of any
/// user's address book, for an Admin, at the version <c>If-Match</c> names (Barefoot#109, #122).
/// </summary>
public sealed class RecipientChangeEndpointsTests
{
    private const string Route = "/users/{userId:guid}/recipients/{id:guid}";

    private static readonly Guid Owner = Guid.Parse("78000000-0000-4000-8000-000000000001");

    private static readonly Guid Someone = Guid.Parse("78000000-0000-4000-8000-000000000002");

    private readonly InMemoryRecipientStore _store = new();

    private readonly RecipientBook _book;

    private readonly DefaultHttpContext _httpContext = new();



    public RecipientChangeEndpointsTests()
    {
        _book = new RecipientBook(_store, new InMemorySettings(), new InMemoryUserStore());
    }



    [Theory]
    [InlineData("PUT", RecipientEndpoints.UpdateOperationId, "Changes the address and name of a recipient, at the version If-Match names; every search naming it follows.", new[] { 400, 401, 403, 404, 409, 412, 422, 428, 503 })]
    [InlineData("DELETE", RecipientEndpoints.DeleteOperationId, "Removes a recipient, at the version If-Match names, and takes it off every search naming it.", new[] { 401, 403, 404, 412, 428, 503 })]
    public async Task MapRecipients_when_the_api_is_built_maps_the_change_for_ManageAnyUser_with_its_summary_and_problems(string method, string operationId, string summary, int[] statuses)
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single
            (
                candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + Route, StringComparison.Ordinal)
                    && candidate.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.SequenceEqual([method])
            );

        Assert.Equal(operationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal([RecipientEndpoints.Tag], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal(summary, endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()!.Summary);
        Assert.Equal
        (
            [PermissionPolicies.NameOf(Permissions.ManageAnyUser)],
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy)
        );
        Assert.Equal
        (
            statuses,
            endpoint
                .Metadata
                .GetOrderedMetadata<IProducesResponseTypeMetadata>()
                .Where(produces => produces.Type == typeof(ProblemResponse) && produces.ContentTypes.Contains(ProblemWriter.ContentType))
                .Select(produces => produces.StatusCode)
                .Order()
        );
    }



    [Fact]
    public async Task UpdateAsync_when_If_Match_is_current_changes_the_recipient_and_answers_its_new_tag()
    {
        var lee = await AddAsync("lee@example.com");

        var result = await RecipientEndpoints.UpdateAsync(Owner, lee.Id, "\"1\"", new RecipientRequest("lee@work.example.com", "Lee at work"), _book, _httpContext, CancellationToken.None);

        Assert.Equal(new RecipientResponse(lee.Id, Owner, "lee@work.example.com", "Lee at work", 2), result.Value);
        Assert.Equal("\"2\"", _httpContext.Response.Headers.ETag.ToString());
    }



    [Theory]
    [InlineData(null)]
    [InlineData("*")]
    public async Task UpdateAsync_when_If_Match_is_missing_or_any_is_refused_as_required_and_so_is_DeleteAsync(string? ifMatch)
    {
        var lee = await AddAsync("lee@example.com");

        var update = await Assert.ThrowsAsync<ErrorCodeException>(() => RecipientEndpoints.UpdateAsync(Owner, lee.Id, ifMatch, new RecipientRequest("x@example.com", "X"), _book, _httpContext, CancellationToken.None));
        var delete = await Assert.ThrowsAsync<ErrorCodeException>(() => RecipientEndpoints.DeleteAsync(Owner, lee.Id, ifMatch, _book, CancellationToken.None));

        Assert.Same(PreconditionErrors.Required, update.Code);
        Assert.Same(PreconditionErrors.Required, delete.Code);
        Assert.Equal([lee], await _book.ListAsync(Owner, CancellationToken.None));
    }



    [Fact]
    public async Task UpdateAsync_when_If_Match_is_stale_is_refused_as_failed_and_so_is_DeleteAsync()
    {
        var lee = await AddAsync("lee@example.com");

        var update = await Assert.ThrowsAsync<ErrorCodeException>(() => RecipientEndpoints.UpdateAsync(Owner, lee.Id, "\"2\"", new RecipientRequest("x@example.com", "X"), _book, _httpContext, CancellationToken.None));
        var delete = await Assert.ThrowsAsync<ErrorCodeException>(() => RecipientEndpoints.DeleteAsync(Owner, lee.Id, "\"2\"", _book, CancellationToken.None));

        Assert.Same(PreconditionErrors.Failed, update.Code);
        Assert.Same(PreconditionErrors.Failed, delete.Code);
    }



    [Fact]
    public async Task UpdateAsync_when_the_body_is_missing_is_refused_as_malformed()
    {
        var lee = await AddAsync("lee@example.com");

        var refusal = await Assert.ThrowsAsync<ErrorCodeException>(() => RecipientEndpoints.UpdateAsync(Owner, lee.Id, "\"1\"", null, _book, _httpContext, CancellationToken.None));

        Assert.Same(GeneralErrors.Malformed, refusal.Code);
    }



    [Fact]
    public async Task UpdateAsync_when_the_recipient_is_another_users_is_refused_with_not_found_and_so_is_DeleteAsync()
    {
        var lee = await AddAsync("lee@example.com");

        var update = await Assert.ThrowsAsync<ErrorCodeException>(() => RecipientEndpoints.UpdateAsync(Someone, lee.Id, "\"1\"", new RecipientRequest("x@example.com", "X"), _book, _httpContext, CancellationToken.None));
        var delete = await Assert.ThrowsAsync<ErrorCodeException>(() => RecipientEndpoints.DeleteAsync(Someone, lee.Id, "\"1\"", _book, CancellationToken.None));

        Assert.Same(RecipientErrors.NotFound, update.Code);
        Assert.Same(RecipientErrors.NotFound, delete.Code);
    }



    [Fact]
    public async Task DeleteAsync_when_If_Match_is_current_removes_the_recipient_and_answers_204()
    {
        var lee = await AddAsync("lee@example.com");

        var result = await RecipientEndpoints.DeleteAsync(Owner, lee.Id, "\"1\"", _book, CancellationToken.None);

        Assert.IsType<NoContent>(result);
        Assert.Empty(await _book.ListAsync(Owner, CancellationToken.None));
    }



    [Fact]
    public async Task UpdateAsync_when_given_no_book_or_context_throws_and_DeleteAsync_when_given_no_book_throws()
    {
        var request = new RecipientRequest("x@example.com", "X");

        await Assert.ThrowsAsync<ArgumentNullException>("book", () => RecipientEndpoints.UpdateAsync(Owner, Guid.Empty, "\"1\"", request, null!, _httpContext, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("httpContext", () => RecipientEndpoints.UpdateAsync(Owner, Guid.Empty, "\"1\"", request, _book, null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("book", () => RecipientEndpoints.DeleteAsync(Owner, Guid.Empty, "\"1\"", null!, CancellationToken.None));
    }



    private async Task<RecipientResponse> AddAsync(string address)
    {
        return (await _store.AddAsync(new NewRecipient(Owner, address, "Someone"), CancellationToken.None))!;
    }
}
