using System.Globalization;
using Microsoft.Extensions.Configuration;
using Wolfgang.Barefoot.Data.Readiness;

namespace Wolfgang.Barefoot.Maintenance;

/// <summary>
/// The two settings that say what a used-up free allowance looks like (ADR 0001 §1), and the
/// sentence the tool prints when it sees one (ADR 0001 §3).
/// </summary>
internal static class FreeQuota
{
    /// <summary>
    /// The key of the error numbers: a list, or one value with the numbers separated by commas.
    /// </summary>
    public const string ErrorNumbersKey = "Database:FreeQuotaErrorNumbers";

    /// <summary>The key of the message pattern: a regular expression.</summary>
    public const string MessagePatternKey = "Database:FreeQuotaMessagePattern";

    /// <summary>What the tool says when one of the two settings cannot be used.</summary>
    public const string NotValid =
        "The setting Database:FreeQuotaErrorNumbers or Database:FreeQuotaMessagePattern is not valid. The first is a list of whole numbers, the second a regular expression.";



    /// <summary>
    /// Makes the classifier the configuration describes. A setting that is absent has the default
    /// of ADR 0001.
    /// </summary>
    /// <param name="configuration">Where the two settings are read from.</param>
    /// <param name="errorNumbersOf">Gives the error numbers one exception of the provider carries.</param>
    /// <returns>The classifier, or <see langword="null"/> when a setting is not valid.</returns>
    public static FreeQuotaClassifier? Read
    (
        IConfiguration configuration,
        Func<Exception, IEnumerable<int>> errorNumbersOf
    )
    {
        var numbers = ErrorNumbers(configuration.GetSection(ErrorNumbersKey));
        // Stryker disable once Block : without this return the classifier is built from no numbers, which throws an ArgumentException that the catch below turns into the same null, so the change is not one a test can see.
        if (numbers is null)
        {
            return null;
        }

        var pattern = configuration[MessagePatternKey];

        try
        {
            return new FreeQuotaClassifier
            (
                numbers,
                string.IsNullOrWhiteSpace(pattern) ? FreeQuotaClassifier.DefaultMessagePattern : pattern,
                errorNumbersOf
            );
        }
        // Stryker disable once Block : an emptied catch block ends the method with the default value, which is the same null, so the change is not one a test can see.
        catch (ArgumentException)
        {
            return null;
        }
    }



    /// <summary>
    /// The sentence for a used-up allowance: when the database comes back, in UTC and in the time of
    /// this machine.
    /// </summary>
    /// <param name="clock">The clock, and the time zone of this machine.</param>
    public static string Sentence(TimeProvider clock)
    {
        var resets = FreeQuotaClassifier.ResetsAtUtc(clock.GetUtcNow());
        var local = TimeZoneInfo.ConvertTime(resets, clock.LocalTimeZone);

        return string.Create
        (
            CultureInfo.InvariantCulture,
            $"Monthly free database allowance used up. The database is paused until {resets:d MMMM yyyy HH:mm} UTC ({local:h:mm tt d MMMM}, local time)."
        );
    }



    /// <summary>
    /// Every error number in <paramref name="failure"/> and in the exceptions inside it, for the log.
    /// </summary>
    /// <param name="failure">What a failed attempt to connect threw.</param>
    /// <param name="errorNumbersOf">Gives the error numbers one exception of the provider carries.</param>
    public static string NumbersIn(Exception failure, Func<Exception, IEnumerable<int>> errorNumbersOf)
    {
        var numbers = new List<int>();
        for (var exception = failure; exception is not null; exception = exception.InnerException)
        {
            numbers.AddRange(errorNumbersOf(exception));
        }

        return numbers.Count == 0
            ? "none"
            : string.Join(", ", numbers.Select(number => number.ToString(CultureInfo.InvariantCulture)));
    }



    private static List<int>? ErrorNumbers(IConfigurationSection section)
    {
        IEnumerable<string?> values = section.Value is { } list
            ? list.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            : section.GetChildren().Select(child => child.Value);

        var numbers = new List<int>();
        foreach (var value in values)
        {
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
            {
                return null;
            }

            numbers.Add(number);
        }

        return numbers.Count == 0 ? [.. FreeQuotaClassifier.DefaultErrorNumbers] : numbers;
    }
}
