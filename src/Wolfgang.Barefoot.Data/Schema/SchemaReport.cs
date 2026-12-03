using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.SystemStatus;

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



    /// <summary>
    /// Refuses to go on unless the database is at the schema this build expects.
    /// </summary>
    /// <param name="status">What the probe found.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="DatabaseErrors.NewerSchema"/>: the database has migrations this build does not
    /// know, so nothing may be read or written.
    /// <see cref="DatabaseErrors.MissingMigration"/>: the database is behind; the message names
    /// the migrations that are missing.
    /// </exception>
    public static void RequireUpToDate(SchemaStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);

        switch (status.State)
        {
            case SchemaState.NewerSchema:
                throw new ErrorCodeException(DatabaseErrors.NewerSchema);

            case SchemaState.MissingMigration:
                throw new ErrorCodeException(DatabaseErrors.MissingMigration, string.Join(", ", status.Pending));

            default:
                return;
        }
    }
}
