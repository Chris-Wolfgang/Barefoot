using Wolfgang.Barefoot.Obe.Catalog;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Catalog;

/// <summary>
/// The page data is found as flat JSON objects, however many script strings they were written into
/// (docs/API-NOTES.md, "Catalogs"; Barefoot#89).
/// </summary>
public sealed class EmbeddedObjectsTests
{
    private const string Resort = """{"rstCode":"RA","name":"Bay \u0026 Spa","rooms":12}""";



    [Fact]
    public void Having_when_an_object_is_plain_reads_its_string_properties()
    {
        var found = Assert.Single(EmbeddedObjects.Having("<p>" + Resort + "</p>", "rstCode"));

        Assert.Equal
        (
            new Dictionary<string, string>(StringComparer.Ordinal) { ["rstCode"] = "RA", ["name"] = "Bay & Spa" },
            found
        );
    }



    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Having_when_an_object_is_written_into_script_strings_reads_it_as_written(int strings)
    {
        var page = Resort;

        for (var level = 0; level < strings; level++)
        {
            page = CatalogPages.Escaped(page);
        }

        var found = Assert.Single(EmbeddedObjects.Having("x" + page + "y", "rstCode"));

        Assert.Equal("Bay & Spa", found["name"]);
    }



    [Fact]
    public void Having_when_objects_are_nested_reads_only_the_inner_ones()
    {
        var found = EmbeddedObjects.Having("""}{"list":{"rstCode":"RA"},"other":{"rstCode":"RB"}}""", "rstCode");

        Assert.Equal(["RA", "RB"], found.Select(item => item["rstCode"]));
    }



    [Fact]
    public void Having_when_an_object_opens_the_page_reads_it()
    {
        Assert.Equal("RA", Assert.Single(EmbeddedObjects.Having(Resort, "rstCode"))["rstCode"]);
    }



    [Fact]
    public void Having_when_a_brace_closes_an_object_starts_looking_again_at_the_next_brace()
    {
        Assert.Empty(EmbeddedObjects.Having("""{{"rstCode":"RA","n":"}","m":"x"}""", "rstCode"));
    }



    [Theory]
    [InlineData(".form{rstCode:block}")]
    [InlineData("""{"name":"rstCode"}""")]
    [InlineData("""{"rstCode":7}""")]
    [InlineData("""{"rstCode":"RA",}""")]
    [InlineData("""{"rstCode":"RA" """)]
    public void Having_when_no_object_has_the_property_as_a_string_finds_nothing(string page)
    {
        Assert.Empty(EmbeddedObjects.Having(page, "rstCode"));
    }



    [Fact]
    public void Having_when_the_page_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("page", () => EmbeddedObjects.Having(null!, "rstCode"));
    }



    [Fact]
    public void Having_when_the_property_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("property", () => EmbeddedObjects.Having("{}", null!));
    }



    [Theory]
    [InlineData("{", "{")]
    [InlineData("{}", "{}")]
    [InlineData("""{"a":"b\"c"}""", """{"a":"b\"c"}""")]
    [InlineData("""{\"a\":\"b\\\"c\"}""", """{"a":"b\"c"}""")]
    [InlineData("""{\x\""", """{x\""")]
    public void Unescaped_when_given_an_object_takes_off_the_escaping_of_each_string_it_is_in(string text, string json)
    {
        Assert.Equal(json, EmbeddedObjects.Unescaped(text));
    }



    [Theory]
    [InlineData("  Bay  ", true, "Bay")]
    [InlineData("   ", false, "")]
    public void TryGetText_when_the_property_is_there_gives_it_trimmed(string value, bool hasText, string text)
    {
        var found = new Dictionary<string, string>(StringComparer.Ordinal) { ["name"] = value };

        Assert.Equal(hasText, EmbeddedObjects.TryGetText(found, "name", out var read));
        Assert.Equal(text, read);
    }



    [Fact]
    public void TryGetText_when_the_property_is_missing_gives_no_text()
    {
        Assert.False(EmbeddedObjects.TryGetText(new Dictionary<string, string>(StringComparer.Ordinal), "name", out var read));
        Assert.Empty(read);
    }
}
