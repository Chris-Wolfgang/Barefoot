using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Dashboard;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Core.PriceHistory;
using Wolfgang.Barefoot.Core.Results;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.Core.SystemStatus;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.Core.Versioning;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// The way into the API for every process but the API itself and the maintenance tool (ADR 0010):
/// one client per Core interface, over one <see cref="HttpClient"/>.
/// </summary>
/// <example>
/// <code>
/// var api = ApiClient.Create(http, tokens, clock);
/// await api.EnsureCompatibleAsync(cancellationToken);
/// </code>
/// </example>
// MA0049 asks that a type not share its namespace's name. ADR 0010 §6 names the entry point
// ApiClient.Create, and ADR 0009 names the project, and so the namespace, ApiClient.
#pragma warning disable MA0049
public sealed class ApiClient
#pragma warning restore MA0049
{
    private ApiClient(ApiTransport transport, int revision)
    {
        Version = new VersionClient(transport);
        Searches = new SearchClient(transport);
        SearchPreview = new SearchPreviewClient(transport);
        Settings = new SettingClient(transport);
        Issues = new IssueClient(transport);
        SystemStatus = new SystemStatusClient(transport);
        Users = new UserClient(transport);
        Dashboard = new DashboardClient(transport);
        RunMonitor = new RunMonitorClient(transport);
        Recipients = new RecipientClient(transport);
        PriceHistory = new PriceHistoryClient(transport);
        Digests = new DigestClient(transport);
        Runs = new RunClient(transport);
        Catalog = new CatalogClient(transport);
        Readiness = new ReadinessClient(transport);
        Results = new ResultClient(transport);
        ReferenceData = new ReferenceDataClient(transport);
        Revision = revision;
    }



    /// <summary>Which build and contract the API serves.</summary>
    public IVersionService Version { get; }



    /// <summary>The searches the caller sees, and the changes the caller may make to them.</summary>
    public ISearchService Searches { get; }



    /// <summary>What a search would add to a run, worked out without saving it.</summary>
    public ISearchPreviewService SearchPreview { get; }



    /// <summary>The settings registry, and an Admin's changes to its values.</summary>
    public ISettingService Settings { get; }



    /// <summary>The open issues the caller sees, and their acknowledgement.</summary>
    public IIssueService Issues { get; }



    /// <summary>The Admin's view of the system: its dashboard, and what is running.</summary>
    public ISystemStatusService SystemStatus { get; }



    /// <summary>The caller's own account, and an Admin's view of everyone's.</summary>
    public IUserService Users { get; }



    /// <summary>The caller's dashboard, and the latest result of each of the caller's searches.</summary>
    public IDashboardService Dashboard { get; }



    /// <summary>The run in progress, and the history of past runs.</summary>
    public IRunMonitorService RunMonitor { get; }



    /// <summary>
    /// The address books digests are sent to. Typed as the client, not as
    /// <see cref="Core.Digests.IRecipientService"/>, so the caller's own book,
    /// <see cref="RecipientClient.ListOwnAsync"/>, can be read.
    /// </summary>
    public RecipientClient Recipients { get; }



    /// <summary>How a room's price for one check-in moved across the runs that captured it.</summary>
    public IPriceHistoryService PriceHistory { get; }



    /// <summary>
    /// The digests that were mailed, their content, and sending them. Typed as the client, not as
    /// <see cref="IDigestService"/>, so <see cref="DigestClient.ResendFailedAsync"/> can be called.
    /// </summary>
    public DigestClient Digests { get; }



    /// <summary>The worker's side of a run: start or resume it, claim and report its work, end it.</summary>
    public IRunService Runs { get; }



    /// <summary>The scraper's refresh of the airports and resorts the site lists.</summary>
    public ICatalogService Catalog { get; }



    /// <summary>Where the database stands, and the schema it is at.</summary>
    public ReadinessClient Readiness { get; }



    /// <summary>What the runs of a search found: the runs, a run's summary, and its rows.</summary>
    public IResultService Results { get; }



    /// <summary>The resorts and airports the site lists, and what has been said about them.</summary>
    public IReferenceDataService ReferenceData { get; }



    /// <summary>The contract revision this client compares the API's with.</summary>
    internal int Revision { get; }



    /// <summary>
    /// Makes the client.
    /// </summary>
    /// <param name="http">The client to send with; its base address is the API's root, such as <c>https://api.example.com/</c>.</param>
    /// <param name="tokens">Hands out the bearer token of a call that needs a caller.</param>
    /// <param name="clock">Times the waits before a failed call is sent again; a host passes the system clock.</param>
    public static ApiClient Create(HttpClient http, ITokenProvider tokens, TimeProvider clock)
    {
        return Create(http, tokens, clock, ContractVersion.Revision);
    }



    /// <summary>
    /// Makes a client that was built for <paramref name="revision"/>: how a test stands for a client
    /// older or newer than the API.
    /// </summary>
    internal static ApiClient Create(HttpClient http, ITokenProvider tokens, TimeProvider clock, int revision)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(tokens);
        ArgumentNullException.ThrowIfNull(clock);

        return new ApiClient(new ApiTransport(http, tokens, clock), revision);
    }



    /// <summary>
    /// Asks the API which contract revision it serves and stops when this client cannot use it
    /// (ADR 0010 §8). While the API serves <c>v0</c> the two revisions must be equal; once it serves
    /// a frozen version, which changes only additively, only an API older than this client is
    /// refused. Call it before the first real call.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ContractMismatchException">
    /// The API serves another revision during <c>v0</c>, or an older one after it.
    /// </exception>
    /// <exception cref="ApiCallException">The API did not answer <c>GET /version</c> with a success.</exception>
    public async Task EnsureCompatibleAsync(CancellationToken cancellationToken)
    {
        var served = await Version
            .GetVersionAsync(cancellationToken)
            .ConfigureAwait(false);

        var compatibility = VersionCheck.Compare
        (
            served.Revision,
            Revision,
            VersionCheck.IsFrozen(served.ContractVersion)
        );

        if (compatibility != VersionCompatibility.Compatible)
        {
            throw new ContractMismatchException(served.Revision, Revision);
        }
    }
}
