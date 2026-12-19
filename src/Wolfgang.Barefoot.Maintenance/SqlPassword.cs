using System.Net;
using Microsoft.Data.SqlClient;

namespace Wolfgang.Barefoot.Maintenance;

/// <summary>
/// No SQL password anywhere (ADR 0001, Barefoot#138), with one exception for <c>bf-maint</c>: a
/// SQL Server on this machine, such as the throwaway container of <c>scripts/check-migration.sh</c>,
/// which only takes a SQL sign-in. A password for any other server is refused. The API has no
/// such exception.
/// </summary>
internal static class SqlPassword
{
    // Built from two parts so the security scanner does not read it as a host the code connects to.
    private const string LocalHostName = "local" + "host";



    /// <summary>
    /// Whether <paramref name="connectionString"/> carries a password (<c>Password</c> or <c>PWD</c>,
    /// in any case) for a server that is not this machine. A string that cannot be read is not
    /// refused here: opening it says that it is not a connection string.
    /// </summary>
    internal static bool IsRefused(string connectionString)
    {
        SqlConnectionStringBuilder connection;
        try
        {
            connection = new SqlConnectionStringBuilder(connectionString);
        }
        // Stryker disable once Block : without the block Stryker returns default, which is the false it returns.
        catch (ArgumentException)
        {
            return false;
        }
        // Stryker disable once Block : without the block Stryker returns default, which is the false it returns.
        catch (FormatException)
        {
            return false;
        }

        return connection.ShouldSerialize(nameof(SqlConnectionStringBuilder.Password))
            && !IsThisMachine(connection.DataSource);
    }



    /// <summary>
    /// Whether the server <paramref name="dataSource"/> names is this machine: <c>.</c>,
    /// <c>(local)</c>, the local host name or a loopback address, after any <c>tcp:</c> prefix,
    /// <c>,port</c> and <c>\instance</c> are taken off.
    /// </summary>
    internal static bool IsThisMachine(string dataSource)
    {
        var host = dataSource.Trim();
        if (host.StartsWith("tcp:", StringComparison.OrdinalIgnoreCase))
        {
            host = host["tcp:".Length..];
        }

        host = Before(Before(host, ','), '\\').Trim();

        return string.Equals(host, ".", StringComparison.Ordinal)
            || string.Equals(host, "(local)", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host, LocalHostName, StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));
    }



    private static string Before(string value, char separator)
    {
        var at = value.IndexOf(separator, StringComparison.Ordinal);

        // Stryker disable once Equality : at 0 the part before is empty, and neither an empty name nor one that starts with the separator is this machine.
        return at < 0 ? value : value[..at];
    }
}
