namespace Wolfgang.Barefoot.Contracts.SystemStatus;

/// <summary>
/// What <c>GET /system/database</c> returns: whether the serverless database is awake, as the hosting
/// platform reports it (ADR 0001 §5, DESIGN §12). The API asks the platform, never the database, so a
/// paused database stays paused.
/// </summary>
/// <param name="Status">
/// Whether the database is online or paused; <see cref="DatabaseStatus.NotSet"/> when the API is not set
/// up to ask the platform, or the platform did not say.
/// </param>
public sealed record DatabaseStatusResponse(DatabaseStatus Status);
