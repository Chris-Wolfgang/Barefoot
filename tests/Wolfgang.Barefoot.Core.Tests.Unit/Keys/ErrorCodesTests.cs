using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Keys;

public sealed class ErrorCodesTests
{
    [Fact]
    public void All_when_read_holds_the_codes_of_every_part_ordered_by_name()
    {
        var names = ErrorCodes
            .All
            .Select(code => code.Name)
            .ToList();

        Assert.Contains("internal.error", names);
        Assert.Contains("run.not_found", names);
        Assert.Contains("search.name_required", names);
        Assert.Equal(names.Order(StringComparer.Ordinal), names);
        Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
    }



    [Fact]
    public void Named_when_a_code_has_the_name_gives_it_and_nothing_otherwise()
    {
        Assert.Same(RunErrors.NotFound, ErrorCodes.Named("run.not_found"));
        Assert.Null(ErrorCodes.Named("run.no_such_code"));
        Assert.Null(ErrorCodes.Named("RUN.NOT_FOUND"));
    }



    [Fact]
    public void Of_when_types_are_given_reads_the_public_static_codes_of_the_static_classes_only()
    {
        var codes = ErrorCodes.Of([typeof(Sample), typeof(NotStatic), typeof(string)]);

        Assert.Equal([Sample.First, Sample.Second], codes);
        Assert.DoesNotContain(Sample.Hidden, codes);
        Assert.DoesNotContain(NotStatic.Ignored, codes);
        Assert.Equal("sample.text", Sample.NotACode);
    }



    [Fact]
    public void Of_when_two_codes_share_a_name_throws_and_names_it()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => ErrorCodes.Of([typeof(Sample), typeof(Repeat)]));

        Assert.Equal(Sample.First.Name, Repeat.Again.Name);
        Assert.Contains("'sample.first'", exception.Message, StringComparison.Ordinal);
    }



    [Fact]
    public void Of_when_an_argument_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("types", () => ErrorCodes.Of(null!));
        Assert.Throws<ArgumentNullException>("name", () => ErrorCodes.Named(null!));
        Assert.Throws<ArgumentNullException>("types", () => ErrorCodes.ToMarkdown(null!));
    }



    [Fact]
    public void ToMarkdown_when_types_are_given_writes_a_table_per_static_class_ordered_by_class_and_code_name()
    {
        var markdown = ErrorCodes.ToMarkdown([typeof(Sample), typeof(NotStatic), typeof(string), typeof(Piped)]);

        Assert.Equal
        (
            "# Error codes\n\n"
            + "Generated from the `ErrorCode` fields of `Wolfgang.Barefoot.Core` by `ErrorCodes.ToMarkdown()`. Do not\n"
            + "edit this file by hand; change the code and run `scripts/Update-GeneratedDocs.ps1`. A test fails when the\n"
            + "two differ.\n\n"
            + "Every error the API answers with is `application/problem+json` (ADR 0012). Its `type` points at the\n"
            + "row of its code here; its `code`, `status` and `severity` are the first three columns; and its `detail`\n"
            + "is the message with the placeholders filled in. The codes are grouped by the class that declares them.\n"
            + "\n## Piped\n\n"
            + "| Code | Status | Severity | Message |\n"
            + "|---|---|---|---|\n"
            + "| <a id=\"sample-piped\"></a>`sample.piped` | 400 | information | Either {0} \\| or {1}. |\n"
            + "\n## Sample\n\n"
            + "| Code | Status | Severity | Message |\n"
            + "|---|---|---|---|\n"
            + "| <a id=\"sample-first\"></a>`sample.first` | 404 | error | First. |\n"
            + "| <a id=\"sample-second\"></a>`sample.second` | 409 | error | Second. |\n",
            markdown
        );
        Assert.Equal("sample.piped", Piped.Either.Name);
    }



    [Fact]
    public void ToMarkdown_when_two_codes_share_a_name_throws_and_names_it()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => ErrorCodes.ToMarkdown([typeof(Sample), typeof(Repeat)]));

        Assert.Contains("'sample.first'", exception.Message, StringComparison.Ordinal);
    }



    [Fact]
    public void ToMarkdown_when_read_for_Core_has_a_row_with_an_anchor_for_every_code()
    {
        var markdown = ErrorCodes.ToMarkdown();

        Assert.All
        (
            ErrorCodes.All,
            code => Assert.Contains
            (
                $"| <a id=\"{code.Anchor}\"></a>`{code.Name}` | {code.Status} | ",
                markdown,
                StringComparison.Ordinal
            )
        );
        Assert.Contains("\n## GeneralErrors\n", markdown, StringComparison.Ordinal);
    }



    private static class Sample
    {
        public static readonly ErrorCode Second = new("sample.second", 409, "Second.");

        public static readonly ErrorCode First = new("sample.first", 404, "First.");

        public static readonly string NotACode = "sample.text";

        internal static readonly ErrorCode Hidden = new("sample.hidden", 400, "Hidden.");
    }



    private static class Piped
    {
        public static readonly ErrorCode Either = new("sample.piped", 400, "Either {0} | or {1}.", ErrorSeverity.Information);
    }



    private static class Repeat
    {
        public static readonly ErrorCode Again = new("sample.first", 422, "Again.");
    }



    private sealed class NotStatic
    {
        public static readonly ErrorCode Ignored = new("sample.ignored", 400, "Ignored.");
    }
}
