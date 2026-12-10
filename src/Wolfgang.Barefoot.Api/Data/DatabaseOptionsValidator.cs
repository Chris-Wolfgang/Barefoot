using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Data.Readiness;

namespace Wolfgang.Barefoot.Api.Data;

/// <summary>
/// Refuses <see cref="DatabaseOptions"/> the API cannot connect with, naming each key that is wrong.
/// It runs when the host starts, so a bad configuration stops the API before it serves a request.
/// </summary>
internal sealed class DatabaseOptionsValidator : IValidateOptions<DatabaseOptions>
{
    public ValidateOptionsResult Validate(string? name, DatabaseOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();

        if (string.IsNullOrWhiteSpace(options.ConnectionString))
        {
            failures.Add($"{DatabaseOptions.ConnectionStringKey} is not set.");
        }
        else if (!IsConnectionString(options.ConnectionString))
        {
            failures.Add($"{DatabaseOptions.ConnectionStringKey} is not a SQL Server connection string.");
        }

        AddIfNotPositive(failures, nameof(DatabaseOptions.ConnectTimeoutSeconds), options.ConnectTimeoutSeconds);
        AddIfNotPositive(failures, nameof(DatabaseOptions.CommandTimeoutSeconds), options.CommandTimeoutSeconds);
        AddIfNotPositive(failures, nameof(DatabaseOptions.MaxRetryDelaySeconds), options.MaxRetryDelaySeconds);

        if (!IsMessagePattern(options.FreeQuotaMessagePattern))
        {
            failures.Add($"{DatabaseOptions.SectionName}:{nameof(DatabaseOptions.FreeQuotaMessagePattern)} is not a pattern the quota check can use.");
        }

        if (options.MaxRetryCount < 0)
        {
            failures.Add($"{DatabaseOptions.SectionName}:{nameof(DatabaseOptions.MaxRetryCount)} is {options.MaxRetryCount}; it cannot be negative.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }



    private static bool IsConnectionString(string value)
    {
        try
        {
            _ = new SqlConnectionStringBuilder(value);

            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (FormatException)
        {
            return false;
        }
    }



    private static bool IsMessagePattern(string? pattern)
    {
        try
        {
            _ = new FreeQuotaClassifier([], pattern!, _ => []);

            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }



    private static void AddIfNotPositive(List<string> failures, string option, int value)
    {
        if (value <= 0)
        {
            failures.Add($"{DatabaseOptions.SectionName}:{option} is {value}; it must be more than 0.");
        }
    }
}
