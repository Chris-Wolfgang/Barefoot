using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="UserClient"/>: each <see cref="Core.Users.IUserService"/> call becomes the operation it
/// is bound to, signed in, with its version as <c>If-Match</c> where it names one.
/// </summary>
public sealed class UserClientTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private static readonly Guid Id = Guid.Parse("40000000-0000-4000-8000-000000000004");

    private static readonly UserResponse User = new
    (
        Id,
        "Pat",
        "pat@example.com",
        UserRole.Editor,
        ActiveSearchCount: 1,
        ActiveSearchLimit: 5,
        TestClock.DefaultStart,
        DisclaimerVersionAccepted: 2,
        DisclaimerAcceptedUtc: TestClock.DefaultStart,
        CanOwnSearch: true,
        "America/New_York",
        DefaultAdultCount: 2,
        DefaultChildCount: 0,
        DefaultInfantCount: 0,
        SessionsValidAfterUtc: null,
        Version: 7
    );

    private static readonly string Answer = JsonSerializer.Serialize(User, ContractsJson.Default.UserResponse);



    [Fact]
    public async Task SignInAsync_when_called_posts_without_a_version()
    {
        using var handler = Answering(Answer);
        using var http = handler.Client(Root);

        var user = await Client(http).SignInAsync(CancellationToken.None);

        Assert.Equal(User, user);
        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, "api/v0/users/me/sign-in"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task GetCurrentAsync_when_called_reads_the_callers_account()
    {
        using var handler = Answering(Answer);
        using var http = handler.Client(Root);

        Assert.Equal(User, await Client(http).GetCurrentAsync(CancellationToken.None));
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/users/me"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task AcceptDisclaimerAsync_when_called_posts_the_version_accepted()
    {
        using var handler = Answering(Answer);
        using var http = handler.Client(Root);

        await Client(http).AcceptDisclaimerAsync(new AcceptDisclaimerRequest(2), CancellationToken.None);

        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, "api/v0/users/me/terms"), "Bearer token", IfMatch: null, """{"version":2}"""), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task UpdateProfileAsync_when_called_puts_the_profile_at_the_version()
    {
        using var handler = Answering(Answer);
        using var http = handler.Client(Root);

        await Client(http).UpdateProfileAsync(6, new UpdateProfileRequest("America/New_York", 2), CancellationToken.None);

        Assert.Equal
        (
            new RecordedRequest
            (
                HttpMethod.Put,
                new Uri(Root, "api/v0/users/me/profile"),
                "Bearer token",
                "\"6\"",
                """{"timeZoneId":"America/New_York","defaultAdultCount":2,"defaultChildCount":0,"defaultInfantCount":0}"""
            ),
            Assert.Single(handler.Requests)
        );
    }



    [Fact]
    public async Task ListAsync_when_given_a_filter_and_a_page_sends_each_given_value()
    {
        using var handler = Answering("""{"items":[],"nextCursor":null,"previousCursor":null,"firstItemIndex":0,"totalCount":0}""");
        using var http = handler.Client(Root);

        var page = await Client(http).ListAsync(new UserFilter("pat", CanOwnSearchOnly: true), new PageRequest(Size: 10), CancellationToken.None);

        Assert.Empty(page.Items);
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/users?find=pat&canOwnSearchOnly=true&size=10"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task ListAsync_when_not_narrowed_to_owners_leaves_that_value_out()
    {
        using var handler = Answering("""{"items":[],"nextCursor":null,"previousCursor":null,"firstItemIndex":0,"totalCount":0}""");
        using var http = handler.Client(Root);

        await Client(http).ListAsync(new UserFilter(), new PageRequest(), CancellationToken.None);

        Assert.Equal(new Uri(Root, "api/v0/users"), Assert.Single(handler.Requests).Uri);
    }



    [Fact]
    public async Task GetAsync_when_given_an_id_reads_that_user()
    {
        using var handler = Answering(Answer);
        using var http = handler.Client(Root);

        Assert.Equal(User, await Client(http).GetAsync(Id, CancellationToken.None));
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, $"api/v0/users/{Id}"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task SignOutEverywhereAsync_when_called_posts_at_the_version()
    {
        using var handler = Answering(Answer);
        using var http = handler.Client(Root);

        await Client(http).SignOutEverywhereAsync(Id, 7, CancellationToken.None);

        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, $"api/v0/users/{Id}/sign-out-everywhere"), "Bearer token", "\"7\""), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task Calls_when_a_required_value_is_missing_throw_before_sending()
    {
        using var handler = Answering(Answer);
        using var http = handler.Client(Root);
        var client = Client(http);

        await Assert.ThrowsAsync<ArgumentNullException>("request", () => client.AcceptDisclaimerAsync(null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("request", () => client.UpdateProfileAsync(6, null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("filter", () => client.ListAsync(null!, new PageRequest(), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("page", () => client.ListAsync(new UserFilter(), null!, CancellationToken.None));
        Assert.Empty(handler.Requests);
    }



    private static Core.Users.IUserService Client(HttpClient http)
    {
        return ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).Users;
    }



    private static RecordingHttpHandler Answering(string json)
    {
        return new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, json));
    }
}
