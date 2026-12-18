using System.Text.Json;
using Wolfgang.Barefoot.Contracts.Runs;

namespace Wolfgang.Barefoot.Contracts.Tests.Unit.Runs;

/// <summary>
/// The kind of trouble an abort names, and how the abort's body carries it (Barefoot#78).
/// </summary>
public sealed class AbortKindTests
{
    [Theory]
    [InlineData(AbortKind.SiteNotResponding, 0)]
    [InlineData(AbortKind.SiteBlocked, 1)]
    [InlineData(AbortKind.SiteChanged, 2)]
    public void AbortKind_when_stored_keeps_its_number(AbortKind kind, int number)
    {
        Assert.Equal(number, (int)kind);
    }



    [Fact]
    public void Serialize_when_the_request_names_a_kind_writes_its_name()
    {
        var json = JsonSerializer.Serialize(new AbortRunRequest("site down", AbortKind.SiteNotResponding), ContractsJson.Default.AbortRunRequest);

        Assert.Equal("""{"reason":"site down","kind":"SiteNotResponding"}""", json);
    }



    [Fact]
    public void Serialize_when_the_request_names_no_kind_leaves_it_out()
    {
        var json = JsonSerializer.Serialize(new AbortRunRequest("site down"), ContractsJson.Default.AbortRunRequest);

        Assert.Equal("""{"reason":"site down"}""", json);
    }



    [Theory]
    [InlineData("""{"reason":"blocked","kind":"SiteBlocked"}""", AbortKind.SiteBlocked)]
    [InlineData("""{"reason":"blocked","kind":null}""", null)]
    [InlineData("""{"reason":"blocked"}""", null)]
    public void Deserialize_when_the_body_has_or_lacks_a_kind_reads_it(string json, AbortKind? kind)
    {
        Assert.Equal(new AbortRunRequest("blocked", kind), JsonSerializer.Deserialize(json, ContractsJson.Default.AbortRunRequest));
    }



    [Fact]
    public void Deserialize_when_the_kind_is_a_name_the_contract_does_not_know_throws()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize("""{"reason":"x","kind":"Nope"}""", ContractsJson.Default.AbortRunRequest));
    }
}
