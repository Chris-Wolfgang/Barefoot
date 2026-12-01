namespace Wolfgang.Barefoot.Contracts.SystemStatus;

/// <summary>
/// What <c>GET /system/schema</c> returns: the schema the database is at against the one this
/// build expects (docs/API-CONVENTIONS.md, Readiness). It is answerable whatever the state.
/// </summary>
/// <param name="Current">The last migration the database has, or <see langword="null"/> when it has none.</param>
/// <param name="Expected">The last migration this build knows, or <see langword="null"/> when it knows none.</param>
/// <param name="UpToDate">Whether the database is exactly at the schema this build expects.</param>
public sealed record SchemaResponse(string? Current, string? Expected, bool UpToDate);
