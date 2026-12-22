using System.Text.Json.Serialization;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Contracts.PriceHistory;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Settings;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.Contracts.Users;

namespace Wolfgang.Barefoot.Contracts;

/// <summary>
/// How the records of the contract are written as JSON. The API and its client both use this one
/// context, so the two sides cannot write a record differently (ADR 0010 §1).
/// </summary>
/// <remarks>
/// Names are camelCase and an enum is written as its name. A member the reader does not know is
/// ignored, so a client keeps working when the API adds one. A member a record needs is needed in
/// the JSON too: one that is missing, or <c>null</c> where the record does not allow it, makes the
/// text unreadable, so code that takes a record can trust what its declaration says and a caller
/// that leaves a member out hears of it as a malformed request. A record is added here in the pull
/// request that adds the endpoint that carries it.
/// </remarks>
[JsonSourceGenerationOptions
(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true
)]
[JsonSerializable(typeof(AbortRunRequest))]
[JsonSerializable(typeof(AcceptDisclaimerRequest))]
[JsonSerializable(typeof(Page<AirportResponse>))]
[JsonSerializable(typeof(AirportResponse))]
[JsonSerializable(typeof(AirportSnapshot))]
[JsonSerializable(typeof(CatalogRefreshResponse))]
[JsonSerializable(typeof(CatalogStatusResponse))]
[JsonSerializable(typeof(ResortSnapshot))]
[JsonSerializable(typeof(ClaimedFlightSet))]
[JsonSerializable(typeof(ClaimedLookup))]
[JsonSerializable(typeof(ClaimRequest))]
[JsonSerializable(typeof(FlightsResult))]
[JsonSerializable(typeof(DashboardResponse))]
[JsonSerializable(typeof(DigestContentResponse))]
[JsonSerializable(typeof(DigestDeliveryResponse))]
[JsonSerializable(typeof(DigestSendResponse))]
[JsonSerializable(typeof(Page<DigestDeliveryResponse>))]
[JsonSerializable(typeof(Page<FlightOptionResponse>))]
[JsonSerializable(typeof(Page<ResultRowResponse>))]
[JsonSerializable(typeof(Page<ResultRunResponse>))]
[JsonSerializable(typeof(Page<RunHistoryResponse>))]
[JsonSerializable(typeof(PriceHistoryOptionsResponse))]
[JsonSerializable(typeof(PriceHistoryResponse))]
[JsonSerializable(typeof(ProblemResponse))]
[JsonSerializable(typeof(RunProgressResponse))]
[JsonSerializable(typeof(RunResponse))]
[JsonSerializable(typeof(RunningResponse))]
[JsonSerializable(typeof(DatabaseStatusResponse))]
[JsonSerializable(typeof(SystemDashboardResponse))]
[JsonSerializable(typeof(SearchRunResponse))]
[JsonSerializable(typeof(StartRunRequest))]
[JsonSerializable(typeof(ReadinessResponse))]
[JsonSerializable(typeof(RecipientRequest))]
[JsonSerializable(typeof(RoomsResult))]
[JsonSerializable(typeof(IReadOnlyList<OpenIssueResponse>))]
[JsonSerializable(typeof(OpenIssueResponse))]
[JsonSerializable(typeof(IReadOnlyList<RecentResultResponse>))]
[JsonSerializable(typeof(IReadOnlyList<RecipientResponse>))]
[JsonSerializable(typeof(RecipientResponse))]
[JsonSerializable(typeof(Page<ResortResponse>))]
[JsonSerializable(typeof(ResortResponse))]
[JsonSerializable(typeof(ResultSummaryResponse))]
[JsonSerializable(typeof(SchemaResponse))]
[JsonSerializable(typeof(SearchDefinition))]
[JsonSerializable(typeof(SearchPreviewResponse))]
[JsonSerializable(typeof(Page<SearchResponse>))]
[JsonSerializable(typeof(SearchResponse))]
[JsonSerializable(typeof(SetAirportTimeZoneRequest))]
[JsonSerializable(typeof(SetSettingRequest))]
[JsonSerializable(typeof(IReadOnlyList<SettingResponse>))]
[JsonSerializable(typeof(SettingResponse))]
[JsonSerializable(typeof(UpdateProfileRequest))]
[JsonSerializable(typeof(UpdateResortRequest))]
[JsonSerializable(typeof(Page<UserResponse>))]
[JsonSerializable(typeof(Page<VocabularyValueResponse>))]
[JsonSerializable(typeof(UserResponse))]
[JsonSerializable(typeof(VersionResponse))]
public sealed partial class ContractsJson : JsonSerializerContext;
