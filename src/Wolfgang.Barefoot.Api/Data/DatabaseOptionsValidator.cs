using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Data.Readiness;

namespace Wolfgang.Barefoot.Api.Data;

/// <summary>
/// Refuses <see cref="DatabaseOptions"/> the API cannot connect with, or would connect with by SQL
/// password (ADR 0001: no SQL password anywhere), naming each key that is wrong and never its value.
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
        else if (Read(options.ConnectionString) is not { } connection)
        {
            failures.Add($"{DatabaseOptions.ConnectionStringKey} is not a SQL Server connection string.");
        }
        else if (CarriesPassword(connection))
        {
            // The value is never quoted: it is the secret.
            failures.Add($"{DatabaseOptions.ConnectionStringKey} carries a password; connect with a managed identity (Authentication=Active Directory Default) instead.");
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



    private static SqlConnectionStringBuilder? Read(string value)
    {
        try
        {
            return new SqlConnectionStringBuilder(value);
        }
        // Stryker disable once Block : without the block Stryker returns default, which is the null it returns.
        catch (ArgumentException)
        {
            return null;
        }
        // Stryker disable once Block : without the block Stryker returns default, which is the null it returns.
        catch (FormatException)
        {
            return null;
        }
    }



    // Password and its synonym PWD, in any case (an empty value is no password). The keyword is read by the
    // parser, so "Password=" inside another quoted value is not mistaken for one.
    private static bool CarriesPassword(SqlConnectionStringBuilder connection) =>
        connection.ShouldSerialize(nameof(SqlConnectionStringBuilder.Password));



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
