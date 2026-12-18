using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Admin.Tests.Unit;

/// <summary>
/// <c>bf search list</c> (ADR 0005, ADR 0007): it checks the API's revision, reads every page of the
/// list of searches, narrowed to one owner when asked, and writes one tab-separated line per search.
/// </summary>
public sealed class SearchCommandTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private static readonly Guid Owner = Guid.Parse("a0000000-0000-4000-8000-00000000000a");

    private static readonly IConfiguration Configured = AdminRun.Configuration(("Api:BaseUrl", Root.AbsoluteUri));

    private static readonly SearchResponse Winter = new
    (
        Guid.Parse("50000000-0000-4000-8000-000000000001"),
        Owner,
        SearchStatus.Active,
        3,
        new SearchDefinition
        {
            Name = "Winter in Negril",
            Brand = Brand.Sandals,
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.Recurring,
        }
    );

    private static readonly SearchResponse Summer = Winter with
    {
        Id = Guid.Parse("50000000-0000-4000-8000-000000000002"),
        OwnerId = Guid.Parse("b0000000-0000-4000-8000-00000000000b"),
        Status = SearchStatus.Draft,
        Definition = Winter.Definition with { Name = "Summer", Brand = Brand.Beaches },
    };



    [Fact]
    public async Task RunAsync_when_listing_every_owner_checks_the_version_reads_every_page_and_writes_a_line_per_search()
    {
        using var network = Answering
        (
            request => request.RequestUri!.Query.Contains("after=next", StringComparison.Ordinal)
                ? PageOf(null, Summer)
                : PageOf("next", Winter)
        );

        var run = await AdminRun.StartAsync(["search", "list"], Configured, network: network);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal
        (
            $"{Winter.Id}\t{Owner}\tActive\tSandals\tWinter in Negril{Environment.NewLine}"
            + $"{Summer.Id}\t{Summer.OwnerId}\tDraft\tBeaches\tSummer{Environment.NewLine}",
            run.Output
        );
        Assert.Equal
        (
            [
                new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/version"), null),
                new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/searches?size=200"), "Bearer"),
                new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/searches?after=next&size=200"), "Bearer"),
            ],
            network.Requests
        );
    }



    [Fact]
    public async Task RunAsync_when_given_an_owner_asks_only_for_their_searches()
    {
        using var network = Answering(_ => PageOf(null, Winter));

        var run = await AdminRun.StartAsync(["search", "list", "--owner", Owner.ToString()], Configured, network: network);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal(SearchCommand.Line(Winter) + Environment.NewLine, run.Output);
        Assert.Equal(new Uri(Root, $"api/v0/searches?ownerId={Owner}&size=200"), network.Requests[^1].Uri);
    }



    [Fact]
    public async Task RunAsync_when_there_are_no_searches_writes_nothing_and_exits_Ok()
    {
        using var network = Answering(_ => PageOf(null));

        var run = await AdminRun.StartAsync(["search", "list"], Configured, network: network);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Empty(run.Output);
    }



    [Fact]
    public async Task RunAsync_when_the_owner_is_not_an_id_exits_Usage_without_a_call()
    {
        using var network = Answering(_ => PageOf(null));

        var run = await AdminRun.StartAsync(["search", "list", "--owner", "ada"], Configured, network: network);

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.NotEmpty(run.Error);
        Assert.Empty(network.Requests);
    }



    [Fact]
    public async Task RunAsync_when_the_API_is_older_says_so_and_exits_VersionMismatch_without_listing()
    {
        using var network = new RecordingHttpHandler(_ => Version(ContractVersion.Revision - 1));

        var run = await AdminRun.StartAsync(["search", "list"], Configured, network: network);

        Assert.Equal(ExitCode.VersionMismatch, run.ExitCode);
        Assert.Single(network.Requests);
    }



    [Fact]
    public async Task RunAsync_when_the_address_is_not_set_exits_Usage()
    {
        var run = await AdminRun.StartAsync(["search", "list"], AdminRun.Configuration());

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.Equal(ApiConnection.NotSet + Environment.NewLine, run.Error);
    }



    [Fact]
    public async Task RunAsync_when_the_caller_is_not_signed_in_logs_the_answer_and_exits_Failed()
    {
        using var network = Answering(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        var run = await AdminRun.StartAsync(["search", "list"], Configured, network: network);

        Assert.Equal(ExitCode.Failed, run.ExitCode);
        Assert.Equal("bf failed: The API answered 401.", Assert.Single(run.Logged, line => line.Level == LogLevel.Error).Message);
    }



    [Theory]
    [InlineData("search", "Reads the stored searches.", "list")]
    [InlineData("search list", "Lists every owner's searches, one to a line", "Only the searches of this person, by user id.")]
    public async Task RunAsync_when_asked_for_help_says_what_the_verb_and_its_option_do(string command, string says, string alsoSays)
    {
        var run = await AdminRun.StartAsync([.. command.Split(' '), "--help"], Configured);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Contains(says, run.Output, StringComparison.Ordinal);
        Assert.Contains(alsoSays, run.Output, StringComparison.Ordinal);
    }



    private static RecordingHttpHandler Answering(Func<HttpRequestMessage, HttpResponseMessage> searches)
    {
        return new RecordingHttpHandler
        (
            request => request.RequestUri!.AbsolutePath.EndsWith("/version", StringComparison.Ordinal)
                ? Version(ContractVersion.Revision)
                : searches(request)
        );
    }



    private static HttpResponseMessage PageOf(string? next, params SearchResponse[] items)
    {
        return RecordingHttpHandler.Json
        (
            HttpStatusCode.OK,
            JsonSerializer.Serialize(new Page<SearchResponse>(items, next, null, 0, items.Length), ContractsJson.Default.PageSearchResponse)
        );
    }



    private static HttpResponseMessage Version(int revision)
    {
        return RecordingHttpHandler.Json
        (
            HttpStatusCode.OK,
            string.Create(CultureInfo.InvariantCulture, $$"""{"buildVersion":"1.0.0","contractVersion":"v0","revision":{{revision}}}""")
        );
    }
}
