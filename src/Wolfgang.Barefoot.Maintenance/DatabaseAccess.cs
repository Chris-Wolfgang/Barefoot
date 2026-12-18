using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Data;
using Wolfgang.Barefoot.Data.Readiness;

namespace Wolfgang.Barefoot.Maintenance;

/// <summary>
/// What a verb needs to reach the database: where the connection string is, how a context is made
/// on it, and what tells a used-up free allowance from an unreachable server.
/// </summary>
/// <param name="Configuration">Where the connection string and the <c>Database</c> settings are read from.</param>
/// <param name="OpenContext">Makes a context on a connection string, without opening a connection.</param>
/// <param name="ErrorNumbersOf">Gives the error numbers one exception of the provider carries.</param>
/// <param name="Quota">Tells a used-up free allowance from any other failure; read from the configuration at start.</param>
/// <param name="Clock">The clock the reset of the free allowance is counted from.</param>
/// <param name="Log">The log of the host.</param>
internal sealed record DatabaseAccess
(
    IConfiguration Configuration,
    Func<string, BarefootDbContext> OpenContext,
    Func<Exception, IEnumerable<int>> ErrorNumbersOf,
    FreeQuotaClassifier Quota,
    TimeProvider Clock,
    ILogger Log
);
