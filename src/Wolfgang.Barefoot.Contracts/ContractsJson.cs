using System.Text.Json.Serialization;

namespace Wolfgang.Barefoot.Contracts;

/// <summary>
/// How the records of the contract are written as JSON. The API and its client both use this one
/// context, so the two sides cannot write a record differently (ADR 0010 §1).
/// </summary>
/// <remarks>
/// Names are camelCase and an enum is written as its name. A member the reader does not know is
/// ignored, so a client keeps working when the API adds one. A record is added here in the pull
/// request that adds the endpoint that carries it.
/// </remarks>
[JsonSourceGenerationOptions
(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true
)]
[JsonSerializable(typeof(ProblemResponse))]
[JsonSerializable(typeof(VersionResponse))]
public sealed partial class ContractsJson : JsonSerializerContext;
