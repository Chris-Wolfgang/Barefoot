using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Wolfgang.Barefoot.Tests.Architecture.Scanning;

namespace Wolfgang.Barefoot.Tests.Architecture.Rules;

/// <summary>
/// A room-vocabulary value is never deleted: one no result shows any more is only told stale
/// (DESIGN §7; Barefoot#93). The rule reads syntax only, so it needs no reference to the code it
/// checks, and it sees the plain ways to delete a row: an EF remove or bulk delete on the
/// vocabulary set, a migration's <c>DeleteData</c> on its table, and SQL that deletes from it.
/// </summary>
internal static class VocabularySourceRules
{
    /// <summary>The source directory the rule reads.</summary>
    public const string SourceDirectory = "src/";



    /// <summary>The table of the vocabulary values.</summary>
    public const string TableName = "vocabulary_value";



    /// <summary>The EF calls that delete the rows they are given or that a query finds.</summary>
    public static readonly IReadOnlyList<string> DeleteCalls = ["Remove", "RemoveRange", "ExecuteDelete", "ExecuteDeleteAsync"];



    /// <summary>What names the vocabulary set in the receiver of a call: the context's set or EF's <c>Set</c> of the entity.</summary>
    public static readonly IReadOnlyList<string> SetNames = ["VocabularyValues", "Set<VocabularyValue>"];



    /// <summary>
    /// One line per place in <c>src/</c> that deletes vocabulary values, as <c>path(line): what</c>,
    /// in the order of the files and of their lines.
    /// </summary>
    public static IReadOnlyList<string> VocabularyDeletesIn(IEnumerable<SourceFile> sources)
    {
        return sources
            .Where(source => source.Path.StartsWith(SourceDirectory, StringComparison.Ordinal))
            .OrderBy(source => source.Path, StringComparer.Ordinal)
            .SelectMany(DeletesIn)
            .ToList();
    }



    private static IEnumerable<string> DeletesIn(SourceFile source)
    {
        var root = CSharpSyntaxTree
            .ParseText(source.Text)
            .GetRoot();
        var calls = root
            .DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Where(DeletesVocabulary)
            .Select(call => (Line: LineOf(call.GetLocation()), What: ((MemberAccessExpressionSyntax)call.Expression).Name.Identifier.ValueText));
        var statements = root
            .DescendantTokens()
            .Where(DeletesFromTable)
            .Select(token => (Line: LineOf(token.GetLocation()), What: "SQL that deletes from " + TableName));

        return calls
            .Concat(statements)
            .OrderBy(found => found.Line)
            .Select(found => $"{source.Path}({found.Line}): {found.What}");
    }



    private static bool DeletesVocabulary(InvocationExpressionSyntax call)
    {
        if (call.Expression is not MemberAccessExpressionSyntax access)
        {
            return false;
        }

        var name = access.Name.Identifier.ValueText;
        if (string.Equals(name, "DeleteData", StringComparison.Ordinal))
        {
            return call
                .ArgumentList
                .Arguments
                .Any(argument => argument.Expression is LiteralExpressionSyntax literal && string.Equals(literal.Token.ValueText, TableName, StringComparison.Ordinal));
        }

        var receiver = access.Expression.ToString();
        return DeleteCalls.Contains(name, StringComparer.Ordinal)
            && SetNames.Any(set => receiver.Contains(set, StringComparison.Ordinal));
    }



    private static bool DeletesFromTable(SyntaxToken token)
    {
        var isText = token.IsKind(SyntaxKind.StringLiteralToken)
            || token.IsKind(SyntaxKind.SingleLineRawStringLiteralToken)
            || token.IsKind(SyntaxKind.MultiLineRawStringLiteralToken)
            || token.IsKind(SyntaxKind.InterpolatedStringTextToken);

        return isText
            && token.ValueText.Contains("delete", StringComparison.OrdinalIgnoreCase)
            && token.ValueText.Contains(TableName, StringComparison.OrdinalIgnoreCase);
    }



    private static int LineOf(Location location)
    {
        return location.GetLineSpan().StartLinePosition.Line + 1;
    }
}
