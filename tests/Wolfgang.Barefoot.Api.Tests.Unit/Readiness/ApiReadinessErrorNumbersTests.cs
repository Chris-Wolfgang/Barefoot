using System.Reflection;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Api.Readiness;
using Wolfgang.Barefoot.Data.Schema;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Readiness;

public sealed class ApiReadinessErrorNumbersTests
{
    [Fact]
    public async Task Log_when_the_failure_carries_several_error_numbers_lists_them_separated_by_commas()
    {
        var log = new RecordingLogger();
        var failure = SqlServerFailure(53, 40613);
        var readiness = await Readinesses.AfterAsync(_ => Task.FromException<SchemaStatus>(failure));

        ApiReadiness.Log(log, readiness, readiness.State);

        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Contains("SQL error numbers [53, 40613]: ", entry.Message, StringComparison.Ordinal);
    }



    /// <summary>
    /// A <see cref="SqlException"/> carrying one error per number in <paramref name="numbers"/>. SqlClient
    /// builds these only internally and a reachable server is needed for a real one with several errors,
    /// so its internal factory is called by reflection.
    /// </summary>
    private static SqlException SqlServerFailure(params int[] numbers)
    {
        var errors = (SqlErrorCollection)Activator.CreateInstance(typeof(SqlErrorCollection), nonPublic: true)!;
        var add = typeof(SqlErrorCollection).GetMethod("Add", BindingFlags.Instance | BindingFlags.NonPublic)!;

        foreach (var number in numbers)
        {
            add.Invoke(errors, [Error(number)]);
        }

        var create = typeof(SqlException)
            .GetMethods(BindingFlags.Static | BindingFlags.NonPublic)
            .Single(method => string.Equals(method.Name, "CreateException", StringComparison.Ordinal) && method.GetParameters().Length == 2);

        return (SqlException)create.Invoke(null, [errors, "16.0"])!;
    }



    /// <summary>An error of <paramref name="number"/> from SqlError's longest internal constructor, every other value a default.</summary>
    private static SqlError Error(int number)
    {
        var constructor = typeof(SqlError)
            .GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic)
            .OrderByDescending(candidate => candidate.GetParameters().Length)
            .First();

        var arguments = constructor
            .GetParameters()
            .Select(parameter => ArgumentFor(parameter, number))
            .ToArray();

        return (SqlError)constructor.Invoke(arguments);
    }



    private static object? ArgumentFor(ParameterInfo parameter, int number)
    {
        return parameter.Name switch
        {
            "infoNumber" => number,
            "errorMessage" => $"error {number}",
            _ when parameter.ParameterType == typeof(string) => string.Empty,
            _ when parameter.ParameterType.IsValueType => Activator.CreateInstance(parameter.ParameterType),
            _ => null,
        };
    }
}
