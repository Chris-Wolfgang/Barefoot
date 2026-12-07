using System.Text.Json;

namespace Wolfgang.Barefoot.Contracts.Tests.Unit;

public sealed class ContractsJsonTests
{
    [Fact]
    public void Serialize_when_given_a_problem_writes_camelCase_names()
    {
        var problem = new ProblemResponse
        (
            "errors#search-name-taken",
            409,
            "A search named Summer already exists.",
            "search.name_taken",
            "warning",
            "trace-1"
        );

        var json = JsonSerializer.Serialize(problem, ContractsJson.Default.ProblemResponse);

        Assert.Equal
        (
            """{"type":"errors#search-name-taken","status":409,"detail":"A search named Summer already exists.","code":"search.name_taken","severity":"warning","traceId":"trace-1"}""",
            json
        );
    }



    [Fact]
    public void Deserialize_when_given_what_Serialize_wrote_returns_an_equal_record()
    {
        var version = new VersionResponse("1.2.3", ContractVersion.Name, ContractVersion.Revision);

        var json = JsonSerializer.Serialize(version, ContractsJson.Default.VersionResponse);

        Assert.Equal
        (
            version,
            JsonSerializer.Deserialize(json, ContractsJson.Default.VersionResponse)
        );
    }



    [Fact]
    public void Deserialize_when_the_json_has_a_member_the_record_does_not_know_ignores_it()
    {
        const string Json = """{"buildVersion":"1.2.3","contractVersion":"v0","revision":4,"addedLater":true}""";

        Assert.Equal
        (
            new VersionResponse("1.2.3", "v0", 4),
            JsonSerializer.Deserialize(Json, ContractsJson.Default.VersionResponse)
        );
    }



    [Theory]
    [InlineData("""{"buildVersion":"1.2.3","contractVersion":"v0"}""")]
    [InlineData("""{"buildVersion":null,"contractVersion":"v0","revision":4}""")]
    [InlineData("""{}""")]
    public void Deserialize_when_a_member_the_record_needs_is_missing_or_null_refuses_the_text(string json)
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize(json, ContractsJson.Default.VersionResponse));
    }
}
