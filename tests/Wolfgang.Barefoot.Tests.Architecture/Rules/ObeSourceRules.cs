using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Wolfgang.Barefoot.Tests.Architecture.Scanning;

namespace Wolfgang.Barefoot.Tests.Architecture.Rules;

/// <summary>
/// The conventions of the <c>Obe</c> project that can be read from its source. Page text is read
/// only through <c>ExactPattern</c>, which makes every expression anchored, non-backtracking and
/// time-limited (DESIGN §3; Barefoot#84), so no other file of the project names a regular
/// expression type.
/// </summary>
internal static class ObeSourceRules
{
    /// <summary>The directory of the <c>Obe</c> project.</summary>
    public const string ObeDirectory = "src/Wolfgang.Barefoot.Obe/";

    /// <summary>The one file of the <c>Obe</c> project that may build a regular expression.</summary>
    public const string ExactPatternFile = ObeDirectory + "Text/ExactPattern.cs";

    /// <summary>The identifiers that build or run a regular expression without <c>ExactPattern</c>.</summary>
    public static readonly IReadOnlyList<string> RegexNames = ["Regex", "GeneratedRegex", "GeneratedRegexAttribute"];



    /// <summary>
    /// One line per place where a file of the <c>Obe</c> project other than <c>ExactPattern.cs</c>
    /// names a regular expression type, as <c>path(line): token</c>, in the order of the files and of
    /// their lines. A comment or a string that names one is not reported.
    /// </summary>
    public static IReadOnlyList<string> RegexOutsideExactPatternIn(IEnumerable<SourceFile> sources)
    {
        return sources
            .Where
            (
                source => source.Path.StartsWith(ObeDirectory, StringComparison.Ordinal)
                    && !string.Equals(source.Path, ExactPatternFile, StringComparison.Ordinal)
            )
            .OrderBy(source => source.Path, StringComparer.Ordinal)
            .SelectMany
            (
                source => CSharpSyntaxTree
                    .ParseText(source.Text)
                    .GetRoot()
                    .DescendantTokens()
                    .Where(token => token.IsKind(SyntaxKind.IdentifierToken) && RegexNames.Contains(token.ValueText, StringComparer.Ordinal))
                    .Select(token => $"{source.Path}({token.GetLocation().GetLineSpan().StartLinePosition.Line + 1}): {token.ValueText}")
            )
            .ToList();
    }
}
