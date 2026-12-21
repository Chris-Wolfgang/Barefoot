using System.Globalization;
using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Scraper.Tests.Unit;

/// <summary>
/// The run calls of the API as a test writes them: a run, the work it hands out in order, and the
/// status it finishes with. Every request is recorded by <see cref="Network"/>; a test can answer
/// any route itself first with <see cref="Override"/>.
/// </summary>
internal sealed class RunApi : IDisposable
{
    /// <summary>The API's address.</summary>
    public static readonly Uri Root = new("https://api.example.com/");

    /// <summary>The run every test works.</summary>
    public static readonly Guid RunId = Guid.Parse("e0000000-0000-4000-8000-00000000000e");

    /// <summary>The two searches of the run.</summary>
    public static readonly IReadOnlyList<Guid> SearchIds =
    [
        Guid.Parse("50000000-0000-4000-8000-000000000001"),
        Guid.Parse("50000000-0000-4000-8000-000000000002"),
    ];

    private const string Prefix = "/api/v0/";



    public RunApi()
    {
        Network = new RecordingHttpHandler(Answer);
    }



    /// <summary>Records and answers the calls.</summary>
    public RecordingHttpHandler Network { get; }



    /// <summary>The room lookups the claims hand out, in order.</summary>
    public Queue<ClaimedLookup> Lookups { get; } = new();



    /// <summary>The flight sets the claims hand out, in order.</summary>
    public Queue<ClaimedFlightSet> FlightSets { get; } = new();



    /// <summary>Whether <c>runs/resume</c> finds a run; when not, it answers <c>run.nothing_to_resume</c>.</summary>
    public bool CanResume { get; set; } = true;



    /// <summary>The status <c>finish</c> answers.</summary>
    public RunStatus Finished { get; set; } = RunStatus.Complete;



    /// <summary>Answers a route before the script does: the route after the version prefix, or <see langword="null"/> to leave it.</summary>
    public Func<string, HttpResponseMessage?> Override { get; set; } = _ => null;



    /// <summary>The routes called after the version prefix, in order, as <c>METHOD route</c>.</summary>
    public IReadOnlyList<string> Calls => Network
        .Requests
        .Select(request => $"{request.Method} {request.Uri.AbsolutePath[Prefix.Length..]}")
        .ToList();



    /// <summary>The bodies posted to routes ending in <paramref name="suffix"/>, in order.</summary>
    public IReadOnlyList<string> BodiesTo(string suffix)
    {
        return Network
            .Requests
            .Where(request => request.Uri.AbsolutePath.EndsWith(suffix, StringComparison.Ordinal))
            .Select(request => request.Body!)
            .ToList();
    }



    /// <summary>The room results posted, in order.</summary>
    public IReadOnlyList<RoomsResult> RoomResults => Network
        .Requests
        .Where(request => request.Uri.AbsolutePath.Contains("/requests/", StringComparison.Ordinal) && request.Uri.AbsolutePath.EndsWith("/result", StringComparison.Ordinal))
        .Select(request => JsonSerializer.Deserialize(request.Body!, ContractsJson.Default.RoomsResult)!)
        .ToList();



    /// <summary>The flight results posted, in order.</summary>
    public IReadOnlyList<FlightsResult> FlightResults => Network
        .Requests
        .Where(request => request.Uri.AbsolutePath.Contains("/flight-sets/", StringComparison.Ordinal) && request.Uri.AbsolutePath.EndsWith("/result", StringComparison.Ordinal))
        .Select(request => JsonSerializer.Deserialize(request.Body!, ContractsJson.Default.FlightsResult)!)
        .ToList();



    /// <summary>A room lookup the site can be asked for, numbered so that each is told apart.</summary>
    public static ClaimedLookup Lookup(int number, string resortCode = "AAA")
    {
        return new ClaimedLookup
        (
            Guid.Parse(string.Create(CultureInfo.InvariantCulture, $"10000000-0000-4000-8000-{number:D12}")),
            Guid.Parse(string.Create(CultureInfo.InvariantCulture, $"20000000-0000-4000-8000-{number:D12}")),
            DateTimeOffset.UnixEpoch,
            resortCode,
            new DateOnly(2027, 3, 1),
            new DateOnly(2027, 3, 8),
            2,
            0,
            0
        );
    }



    /// <summary>A flight set the site can be asked for, numbered so that each is told apart.</summary>
    public static ClaimedFlightSet FlightSet(int number)
    {
        return new ClaimedFlightSet
        (
            Guid.Parse(string.Create(CultureInfo.InvariantCulture, $"30000000-0000-4000-8000-{number:D12}")),
            Guid.Parse(string.Create(CultureInfo.InvariantCulture, $"40000000-0000-4000-8000-{number:D12}")),
            DateTimeOffset.UnixEpoch,
            "AAA",
            "BBB",
            "CCC",
            new DateOnly(2027, 3, 1),
            new DateOnly(2027, 3, 8),
            Cabin.Economy,
            2,
            0,
            0
        );
    }



    /// <summary>A problem answer with the error code <paramref name="code"/>.</summary>
    public static HttpResponseMessage Problem(HttpStatusCode status, string code)
    {
        return RecordingHttpHandler.Json
        (
            status,
            JsonSerializer.Serialize(new ProblemResponse("t", (int)status, "The API said no.", code, "Warning", "x"), ContractsJson.Default.ProblemResponse)
        );
    }



    public void Dispose() => Network.Dispose();



    private static HttpResponseMessage Run(RunStatus status)
    {
        return RecordingHttpHandler.Json
        (
            HttpStatusCode.OK,
            JsonSerializer.Serialize(new RunResponse(RunId, status, SearchIds, new WorkerSettings(0, 0)), ContractsJson.Default.RunResponse)
        );
    }



    private static HttpResponseMessage Empty()
    {
        return new HttpResponseMessage(HttpStatusCode.NoContent);
    }



    private HttpResponseMessage Answer(HttpRequestMessage request)
    {
        var route = request.RequestUri!.AbsolutePath[Prefix.Length..];

        return Override(route) ?? Scripted(route);
    }



    private HttpResponseMessage Scripted(string route)
    {
        if (string.Equals(route, "version", StringComparison.Ordinal))
        {
            return RecordingHttpHandler.Json
            (
                HttpStatusCode.OK,
                string.Create(CultureInfo.InvariantCulture, $$"""{"buildVersion":"1.0.0","contractVersion":"v0","revision":{{ContractVersion.Revision}}}""")
            );
        }

        if (string.Equals(route, "runs", StringComparison.Ordinal))
        {
            return Run(RunStatus.InProgress);
        }

        if (string.Equals(route, "runs/resume", StringComparison.Ordinal))
        {
            return CanResume
                ? Run(RunStatus.InProgress)
                : Problem(HttpStatusCode.NotFound, "run.nothing_to_resume");
        }

        if (route.EndsWith("/requests/claim", StringComparison.Ordinal))
        {
            return Lookups.TryDequeue(out var lookup)
                ? RecordingHttpHandler.Json(HttpStatusCode.OK, JsonSerializer.Serialize(lookup, ContractsJson.Default.ClaimedLookup))
                : Empty();
        }

        if (route.EndsWith("/flight-sets/claim", StringComparison.Ordinal))
        {
            return FlightSets.TryDequeue(out var flightSet)
                ? RecordingHttpHandler.Json(HttpStatusCode.OK, JsonSerializer.Serialize(flightSet, ContractsJson.Default.ClaimedFlightSet))
                : Empty();
        }

        if (route.EndsWith("/complete", StringComparison.Ordinal))
        {
            return RecordingHttpHandler.Json
            (
                HttpStatusCode.OK,
                JsonSerializer.Serialize(new SearchRunResponse(SearchIds[0], RunStatus.Complete), ContractsJson.Default.SearchRunResponse)
            );
        }

        return route.EndsWith("/finish", StringComparison.Ordinal)
            ? Run(Finished)
            : Empty();
    }
}
