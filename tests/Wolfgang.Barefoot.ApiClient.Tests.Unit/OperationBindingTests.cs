using System.Reflection;
using System.Text.Json;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// The <see cref="OperationAttribute"/> bindings against the committed OpenAPI document (ADR 0010 §4):
/// every client method names an operation the document has, and no operation has two methods.
/// </summary>
/// <remarks>
/// The other half of §4, that every operation has a method, is checked once the client covers the
/// document; until then most operations have none.
/// </remarks>
public sealed class OperationBindingTests
{
    private const string CommittedPath = "docs/api/openapi-v0.json";

    private const string SolutionFileName = "Wolfgang.Barefoot.slnx";



    [Fact]
    public async Task Operations_when_bound_by_the_client_are_each_in_the_document_once()
    {
        var documented = await DocumentedOperationsAsync();

        var bound = Bound();

        Assert.NotEmpty(bound);
        Assert.Empty(bound.Except(documented, StringComparer.Ordinal));
        Assert.Equal(bound.Count, bound.Distinct(StringComparer.Ordinal).Count());
    }



    [Fact]
    public void Id_when_read_is_the_operation_given()
    {
        Assert.Equal("getVersion", new OperationAttribute("getVersion").Id);
    }



    private static List<string> Bound()
    {
        return typeof(ApiClient)
            .Assembly
            .GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Select(method => method.GetCustomAttribute<OperationAttribute>()?.Id)
            .OfType<string>()
            .ToList();
    }



    private static async Task<HashSet<string>> DocumentedOperationsAsync()
    {
        await using var stream = File.OpenRead(Path.Combine(RootAbove(AppContext.BaseDirectory), CommittedPath));
        using var document = await JsonDocument.ParseAsync(stream);

        return document
            .RootElement
            .GetProperty("paths")
            .EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject())
            .Where(operation => operation.Value.ValueKind == JsonValueKind.Object && operation.Value.TryGetProperty("operationId", out _))
            .Select(operation => operation.Value.GetProperty("operationId").GetString()!)
            .ToHashSet(StringComparer.Ordinal);
    }



    private static string RootAbove(string start)
    {
        var directory = new DirectoryInfo(start);

        while (!File.Exists(Path.Combine(directory.FullName, SolutionFileName)))
        {
            directory = directory.Parent!;
        }

        return directory.FullName;
    }
}
