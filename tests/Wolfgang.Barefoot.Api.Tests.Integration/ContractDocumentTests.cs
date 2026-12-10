using Microsoft.AspNetCore.Mvc.Testing;
using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

/// <summary>
/// The served OpenAPI document equals the committed one (ADR 0010 §2). To change the contract, run
/// this project's tests with the environment variable <c>BAREFOOT_UPDATE_OPENAPI</c> set to <c>1</c>
/// and commit the document in the same pull request.
/// </summary>
public sealed class ContractDocumentTests
{
    private const string UpdateFlag = "BAREFOOT_UPDATE_OPENAPI";

    private const string CommittedPath = "docs/api/openapi-v0.json";

    private const string SolutionFileName = "Wolfgang.Barefoot.slnx";



    [Fact]
    public async Task Get_when_compared_with_the_committed_document_is_identical()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var path = Path.Combine(RootAbove(AppContext.BaseDirectory), CommittedPath);

        var served = WithLineFeeds(await client.GetStringAsync(new Uri(ContractDocument.Route, UriKind.Relative)));
        await SaveWhenAskedAsync(Environment.GetEnvironmentVariable(UpdateFlag), path, served);

        Assert.Equal(WithLineFeeds(await File.ReadAllTextAsync(path)), served);
    }



    [Fact]
    public async Task Get_when_read_names_the_contract_version_its_revision_and_no_server()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var served = await client.GetStringAsync(new Uri(ContractDocument.Route, UriKind.Relative));

        Assert.Contains($"\"version\": \"{ContractVersion.Name}\"", served, StringComparison.Ordinal);
        Assert.Contains($"\"{ContractDocument.RevisionMember}\": {ContractVersion.Revision}", served, StringComparison.Ordinal);
        Assert.DoesNotContain("\"servers\"", served, StringComparison.Ordinal);
        Assert.Contains("\"operationId\": \"getVersion\"", served, StringComparison.Ordinal);
    }



    [Fact]
    public async Task SaveWhenAskedAsync_when_the_flag_is_set_writes_the_document()
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        try
        {
            await SaveWhenAskedAsync("1", path, "{}\n");

            Assert.Equal("{}\n", await File.ReadAllTextAsync(path));
        }
        finally
        {
            File.Delete(path);
        }
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    public async Task SaveWhenAskedAsync_when_the_flag_is_not_set_writes_nothing(string? flag)
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        await SaveWhenAskedAsync(flag, path, "{}\n");

        Assert.False(File.Exists(path));
    }



    [Fact]
    public void RootAbove_when_no_directory_above_holds_the_solution_throws()
    {
        Assert.Throws<InvalidOperationException>(() => RootAbove(Path.GetPathRoot(Path.GetTempPath())!));
    }



    [Theory]
    [InlineData("one\r\ntwo\r\n", "one\ntwo\n")]
    [InlineData("one\ntwo\n", "one\ntwo\n")]
    [InlineData(@"""one\r\ntwo""", @"""one\ntwo""")]
    public void WithLineFeeds_when_given_either_line_ending_returns_line_feeds(string text, string expected)
    {
        Assert.Equal(expected, WithLineFeeds(text));
    }



    /// <summary>
    /// Writes the served document over the committed one when the flag says to.
    /// </summary>
    private static Task SaveWhenAskedAsync(string? flag, string path, string served)
    {
        return string.Equals(flag, "1", StringComparison.Ordinal)
            ? File.WriteAllTextAsync(path, served)
            : Task.CompletedTask;
    }



    /// <summary>
    /// The repository root: the nearest directory at or above <paramref name="startDirectory"/> that
    /// holds the solution file.
    /// </summary>
    /// <exception cref="InvalidOperationException">No directory at or above it holds the solution file.</exception>
    private static string RootAbove(string startDirectory)
    {
        var directory = new DirectoryInfo(startDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, SolutionFileName)))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException($"{SolutionFileName} not found above {startDirectory}");
    }



    /// <summary>
    /// The text with Windows line endings turned into line feeds, so a checkout that converted them
    /// still compares equal; and the same inside a JSON string, where a multi-line XML doc comment is
    /// written with the line ending of the machine that serves the document.
    /// </summary>
    private static string WithLineFeeds(string text)
    {
        return text
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace(@"\r\n", @"\n", StringComparison.Ordinal);
    }
}
