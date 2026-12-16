using Wolfgang.Barefoot.Tests.Architecture.Rules;
using Wolfgang.Barefoot.Tests.Architecture.Scanning;

namespace Wolfgang.Barefoot.Tests.Architecture;

/// <summary>
/// <c>Obe</c> reads page text only through <c>ExactPattern</c>, so every expression it runs is
/// anchored, non-backtracking and time-limited (DESIGN §3; Barefoot#84).
/// </summary>
public sealed class ObePatternTests
{
    [Fact]
    public async Task RegexOutsideExactPatternIn_when_given_the_repository_reports_nothing()
    {
        var sources = await RepositoryFiles.SourcesUnderAsync(ObeSourceRules.ObeDirectory);

        Assert.Contains(sources, source => string.Equals(source.Path, ObeSourceRules.ExactPatternFile, StringComparison.Ordinal));
        Assert.Empty(ObeSourceRules.RegexOutsideExactPatternIn(sources));
    }



    [Fact]
    public void RegexOutsideExactPatternIn_when_another_file_builds_an_expression_reports_each_place()
    {
        var sources = new[]
        {
            new SourceFile
            (
                "src/Wolfgang.Barefoot.Obe/Text/PriceText.cs",
                """
                using System.Text.RegularExpressions;

                // A Regex in a comment is not code, and neither is "Regex" in a string.
                internal static partial class PriceText
                {
                    private static readonly Regex Loose = new("\\$[0-9,]+");

                    [GeneratedRegex("[0-9]+")]
                    private static partial Regex Digits();
                }
                """
            ),
            new SourceFile
            (
                "src/Wolfgang.Barefoot.Obe/Text/ExactPattern.cs",
                "internal sealed class ExactPattern { private readonly Regex _regex = new(\"\\\\A\\\\z\"); }"
            ),
            new SourceFile
            (
                "src/Wolfgang.Barefoot.Core/Keys/KeyName.cs",
                "internal static class KeyName { private static readonly Regex Pattern = new(\"x\"); }"
            ),
        };

        Assert.Equal
        (
            [
                "src/Wolfgang.Barefoot.Obe/Text/PriceText.cs(6): Regex",
                "src/Wolfgang.Barefoot.Obe/Text/PriceText.cs(8): GeneratedRegex",
                "src/Wolfgang.Barefoot.Obe/Text/PriceText.cs(9): Regex",
            ],
            ObeSourceRules.RegexOutsideExactPatternIn(sources)
        );
    }
}
