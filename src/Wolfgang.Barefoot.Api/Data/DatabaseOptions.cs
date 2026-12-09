using Wolfgang.Barefoot.Data.Readiness;

namespace Wolfgang.Barefoot.Api.Data;

/// <summary>
/// How the API connects to the database: the connection string <see cref="ConnectionStringKey"/> and
/// the <see cref="SectionName"/> options of ADR 0001 §1, with their documented defaults
/// (docs/SETTINGS.md, Bootstrap configuration).
/// </summary>
internal sealed class DatabaseOptions
{
    /// <summary>The configuration section of the options other than the connection string.</summary>
    public const string SectionName = "Database";

    /// <summary>The name of the connection string under <c>ConnectionStrings</c>.</summary>
    public const string ConnectionStringName = "Barefoot";

    /// <summary>The configuration key of the connection string.</summary>
    public const string ConnectionStringKey = "ConnectionStrings:" + ConnectionStringName;



    /// <summary>The SQL Server connection string; <see langword="null"/> when the configuration has none.</summary>
    public string? ConnectionString { get; set; }



    /// <summary>How long opening a connection may take; resuming the free tier can take a minute.</summary>
    public int ConnectTimeoutSeconds { get; set; } = 90;



    /// <summary>How long one command may take.</summary>
    public int CommandTimeoutSeconds { get; set; } = 60;



    /// <summary>How many times a transient failure is retried.</summary>
    public int MaxRetryCount { get; set; } = 8;



    /// <summary>The longest wait between two retries.</summary>
    public int MaxRetryDelaySeconds { get; set; } = 20;



    /// <summary>SQL Server error numbers retried on top of the provider's own list.</summary>
    public IList<int> AdditionalTransientErrorNumbers { get; set; } = [4060];



    /// <summary>SQL Server error numbers that mean the monthly free allowance is used up.</summary>
    public IList<int> FreeQuotaErrorNumbers { get; set; } = [.. FreeQuotaClassifier.DefaultErrorNumbers];



    /// <summary>A second sign of the used-up allowance: a pattern the failure's message matches.</summary>
    public string FreeQuotaMessagePattern { get; set; } = FreeQuotaClassifier.DefaultMessagePattern;
}
