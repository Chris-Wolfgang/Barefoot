using Wolfgang.Barefoot.Contracts.SystemStatus;

namespace Wolfgang.Barefoot.Data.Schema;

/// <summary>
/// What a caller is told about the schema of the database (Barefoot#126): a schema that is not
/// the one this build expects is a clear state with its own code, not a crash.
/// </summary>
public static class SchemaReport
{
    /// <summary>
    /// The schema as <c>GET /system/schema</c> reports it.
    /// </summary>
    /// <param name="status">What the probe found.</param>
    public static SchemaResponse Of(SchemaStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);

        return new SchemaResponse(status.Current, status.Expected, status.UpToDate);
    }
}
