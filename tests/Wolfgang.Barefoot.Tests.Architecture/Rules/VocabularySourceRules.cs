using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Wolfgang.Barefoot.Tests.Architecture.Scanning;

namespace Wolfgang.Barefoot.Tests.Architecture.Rules;

/// <summary>
/// A room-vocabulary value is never deleted: one no result shows any more is only told stale
/// (DESIGN §7; Barefoot#93). The rule reads syntax only, so it needs no reference to the code it
/// checks, and it sees the plain ways to delete a row: an EF remove or bulk delete on the
/// vocabulary set, on a local, parameter or field that holds the set, or on the context with
/// vocabulary values as the argument; a call that hands the set to a method which deletes
/// through that parameter; a migration's <c>DeleteData</c> on its table; and SQL that deletes
/// from it (Barefoot#968).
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



    /// <summary>The name of the vocabulary entity.</summary>
    public const string EntityName = "VocabularyValue";



    /// <summary>The EF calls on a context that delete the entities they are given.</summary>
    public static readonly IReadOnlyList<string> ContextDeleteCalls = ["Remove", "RemoveRange"];



    /// <summary>The generic types that, of the vocabulary entity, are the set or a query on it.</summary>
    public static readonly IReadOnlyList<string> SetTypes = ["DbSet", "IQueryable", "IOrderedQueryable"];



    /// <summary>
    /// One line per place in <c>src/</c> that deletes vocabulary values, as <c>path(line): what</c>,
    /// in the order of the files and of their lines.
    /// </summary>
    public static IReadOnlyList<string> VocabularyDeletesIn(IEnumerable<SourceFile> sources)
    {
        var files = sources
            .Where(source => source.Path.StartsWith(SourceDirectory, StringComparison.Ordinal))
            .OrderBy(source => source.Path, StringComparer.Ordinal)
            .Select
            (
                source => (source.Path, Root: CSharpSyntaxTree
                    .ParseText(source.Text)
                    .GetRoot())
            )
            .ToList();
        var deletingParameters = DeletingParametersOf(files.Select(file => file.Root));

        return files
            .SelectMany(file => DeletesIn(file.Path, file.Root, deletingParameters))
            .ToList();
    }



    private static IEnumerable<string> DeletesIn(string path, SyntaxNode root, ILookup<string, DeletingParameter> deletingParameters)
    {
        var calls = root
            .DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Select(call => (Line: LineOf(call.GetLocation()), What: DeleteOf(call, deletingParameters)))
            .Where(found => found.What != null);
        var statements = root
            .DescendantTokens()
            .Where(DeletesFromTable)
            .Select(token => (Line: LineOf(token.GetLocation()), What: (string?)("SQL that deletes from " + TableName)));

        return calls
            .Concat(statements)
            .OrderBy(found => found.Line)
            .Select(found => $"{path}({found.Line}): {found.What}");
    }



    private static string? DeleteOf(InvocationExpressionSyntax call, ILookup<string, DeletingParameter> deletingParameters)
    {
        var throughHelper = HelperDeleteOf(call, deletingParameters);
        if (throughHelper != null)
        {
            return throughHelper;
        }

        if (call.Expression is not MemberAccessExpressionSyntax access)
        {
            return null;
        }

        var name = access.Name.Identifier.ValueText;
        if (string.Equals(name, "DeleteData", StringComparison.Ordinal))
        {
            var deletesTable = call
                .ArgumentList
                .Arguments
                .Any(argument => argument.Expression is LiteralExpressionSyntax literal && string.Equals(literal.Token.ValueText, TableName, StringComparison.Ordinal));

            return deletesTable ? name : null;
        }

        if (!DeleteCalls.Contains(name, StringComparer.Ordinal))
        {
            return null;
        }

        var receiver = access.Expression;
        if (MentionsSet(receiver) || HoldsSet(RootOf(receiver)))
        {
            return name;
        }

        var removesVocabulary = ContextDeleteCalls.Contains(name, StringComparer.Ordinal)
            && IsContext(ContextNameOf(receiver))
            && call
                .ArgumentList
                .Arguments
                .Any(argument => IsVocabulary(argument.Expression));

        return removesVocabulary ? name : null;
    }



    /// <summary>
    /// The call hands the vocabulary set to a method of <c>src/</c> that deletes through the
    /// parameter it lands in, as <c>Method (Delete)</c>; otherwise <see langword="null"/>.
    /// </summary>
    private static string? HelperDeleteOf(InvocationExpressionSyntax call, ILookup<string, DeletingParameter> deletingParameters)
    {
        var callee = call.Expression switch
        {
            SimpleNameSyntax simple => simple,
            MemberAccessExpressionSyntax access => access.Name,
            _ => null,
        };
        if (callee == null)
        {
            return null;
        }

        var candidates = deletingParameters[callee.Identifier.ValueText].ToList();
        var arguments = call.ArgumentList.Arguments;
        for (var index = 0; index < arguments.Count; index++)
        {
            var argument = arguments[index];
            if (!MentionsSet(argument.Expression))
            {
                continue;
            }

            var named = argument.NameColon?.Name.Identifier.ValueText;
            var match = candidates.FirstOrDefault
            (
                parameter => named == null
                    ? parameter.Index == index
                    : string.Equals(parameter.Name, named, StringComparison.Ordinal)
            );
            if (match != null)
            {
                return $"{callee.Identifier.ValueText} ({match.Delete})";
            }
        }

        return null;
    }



    /// <summary>
    /// Every parameter of a method or local function that a delete call is made on, by the name of
    /// its method.
    /// </summary>
    private static ILookup<string, DeletingParameter> DeletingParametersOf(IEnumerable<SyntaxNode> roots)
    {
        return roots
            .SelectMany(root => root.DescendantNodes())
            .SelectMany
            (
                node => node switch
                {
                    MethodDeclarationSyntax method => DeletingParametersOf(method.Identifier.ValueText, method.ParameterList, method),
                    LocalFunctionStatementSyntax function => DeletingParametersOf(function.Identifier.ValueText, function.ParameterList, function),
                    _ => [],
                }
            )
            .ToLookup(parameter => parameter.Method, StringComparer.Ordinal);
    }



    private static IEnumerable<DeletingParameter> DeletingParametersOf(string method, ParameterListSyntax parameters, SyntaxNode body)
    {
        var deletes = body
            .DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Select(call => call.Expression)
            .OfType<MemberAccessExpressionSyntax>()
            .Where(access => DeleteCalls.Contains(access.Name.Identifier.ValueText, StringComparer.Ordinal))
            .Select(access => (Root: RootOf(access.Expression)?.Identifier.ValueText, Delete: access.Name.Identifier.ValueText))
            .ToList();

        for (var index = 0; index < parameters.Parameters.Count; index++)
        {
            var name = parameters.Parameters[index].Identifier.ValueText;
            var delete = deletes.FirstOrDefault(found => string.Equals(found.Root, name, StringComparison.Ordinal));
            if (delete.Delete != null)
            {
                yield return new DeletingParameter(method, index, name, delete.Delete);
            }
        }
    }



    /// <summary>The name is a local, parameter, field or property that holds the vocabulary set or a query on it.</summary>
    private static bool HoldsSet(SimpleNameSyntax? name)
    {
        return name != null
            && DeclarationsOf(name).Any
            (
                declaration => (declaration.Type != null && IsSetType(declaration.Type))
                    || (declaration.Value != null && MentionsSet(declaration.Value))
            );
    }



    /// <summary>The expression is, holds or finds vocabulary values.</summary>
    private static bool IsVocabulary(ExpressionSyntax expression)
    {
        if (MentionsSet(expression) || CreatesEntity(expression))
        {
            return true;
        }

        return expression is IdentifierNameSyntax name
            && DeclarationsOf(name).Any
            (
                declaration => (declaration.Type != null && NamesEntity(declaration.Type))
                    || (declaration.Value != null && (MentionsSet(declaration.Value) || CreatesEntity(declaration.Value)))
            );
    }



    /// <summary>The name is a context: named for one, or declared with a type whose name ends in <c>Context</c>.</summary>
    private static bool IsContext(SimpleNameSyntax? name)
    {
        return name != null
            && (name.Identifier.ValueText.Contains("context", StringComparison.OrdinalIgnoreCase)
                || DeclarationsOf(name).Any(declaration => declaration.Type != null && RightmostOf(declaration.Type).EndsWith("Context", StringComparison.Ordinal)));
    }



    /// <summary>
    /// What declares the name where it is used: the parameters, locals, <c>foreach</c> variables and
    /// assignments of the enclosing member, and the fields and properties of the enclosing type.
    /// </summary>
    private static IEnumerable<(TypeSyntax? Type, ExpressionSyntax? Value)> DeclarationsOf(SimpleNameSyntax name)
    {
        var text = name.Identifier.ValueText;
        var member = name
            .Ancestors()
            .OfType<MemberDeclarationSyntax>()
            .FirstOrDefault(ancestor => ancestor is not BaseTypeDeclarationSyntax);
        var type = name
            .Ancestors()
            .OfType<TypeDeclarationSyntax>()
            .FirstOrDefault();
        var inMember = member == null
            ? []
            : member
                .DescendantNodesAndSelf()
                .SelectMany
                (
                    node => node switch
                    {
                        ParameterSyntax parameter when Is(parameter.Identifier, text) => [(parameter.Type, (ExpressionSyntax?)null)],
                        VariableDeclaratorSyntax variable when Is(variable.Identifier, text) && variable.Parent is VariableDeclarationSyntax declaration =>
                            [(declaration.Type.IsVar ? null : declaration.Type, variable.Initializer?.Value)],
                        ForEachStatementSyntax loop when Is(loop.Identifier, text) => [(loop.Type.IsVar ? null : loop.Type, loop.Expression)],
                        AssignmentExpressionSyntax { Left: IdentifierNameSyntax left } assignment when Is(left.Identifier, text) => [((TypeSyntax?)null, assignment.Right)],
                        _ => Array.Empty<(TypeSyntax?, ExpressionSyntax?)>(),
                    }
                );
        var inType = type == null
            ? []
            : type
                .Members
                .SelectMany
                (
                    node => node switch
                    {
                        FieldDeclarationSyntax field => field
                            .Declaration
                            .Variables
                            .Where(variable => Is(variable.Identifier, text))
                            .Select(variable => ((TypeSyntax?)field.Declaration.Type, variable.Initializer?.Value)),
                        PropertyDeclarationSyntax property when Is(property.Identifier, text) =>
                            [(property.Type, property.Initializer?.Value ?? property.ExpressionBody?.Expression)],
                        _ => Array.Empty<(TypeSyntax?, ExpressionSyntax?)>(),
                    }
                );

        return inMember.Concat(inType);
    }



    private static bool Is(SyntaxToken identifier, string text)
    {
        return string.Equals(identifier.ValueText, text, StringComparison.Ordinal);
    }



    /// <summary>The leftmost name of a chain of member accesses and calls; <c>this.x</c> gives <c>x</c>.</summary>
    private static SimpleNameSyntax? RootOf(ExpressionSyntax expression)
    {
        while (true)
        {
            switch (expression)
            {
                case MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } access:
                    return access.Name;
                case MemberAccessExpressionSyntax access:
                    expression = access.Expression;
                    break;
                case InvocationExpressionSyntax invocation:
                    expression = invocation.Expression;
                    break;
                case ParenthesizedExpressionSyntax parenthesized:
                    expression = parenthesized.Expression;
                    break;
                case PostfixUnaryExpressionSyntax postfix:
                    expression = postfix.Operand;
                    break;
                case SimpleNameSyntax name:
                    return name;
                default:
                    return null;
            }
        }
    }



    /// <summary>The receiver when it is a name on its own (<c>x</c> or <c>this.x</c>), the shape of a call on the context itself.</summary>
    private static SimpleNameSyntax? ContextNameOf(ExpressionSyntax receiver)
    {
        return receiver switch
        {
            IdentifierNameSyntax name => name,
            MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } access => access.Name,
            _ => null,
        };
    }



    private static bool MentionsSet(SyntaxNode node)
    {
        var text = node.ToString();

        return SetNames.Any(set => text.Contains(set, StringComparison.Ordinal));
    }



    private static bool CreatesEntity(ExpressionSyntax expression)
    {
        return expression
            .DescendantNodesAndSelf()
            .OfType<ObjectCreationExpressionSyntax>()
            .Any(creation => NamesEntity(creation.Type));
    }



    private static bool NamesEntity(TypeSyntax type)
    {
        return type
            .DescendantNodesAndSelf()
            .OfType<SimpleNameSyntax>()
            .Any(name => Is(name.Identifier, EntityName));
    }



    private static bool IsSetType(TypeSyntax type)
    {
        var outer = type is QualifiedNameSyntax qualified ? qualified.Right : type;

        return outer is GenericNameSyntax generic
            && SetTypes.Contains(generic.Identifier.ValueText, StringComparer.Ordinal)
            && generic.TypeArgumentList.Arguments.Any(NamesEntity);
    }



    private static string RightmostOf(TypeSyntax type)
    {
        return type switch
        {
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            SimpleNameSyntax simple => simple.Identifier.ValueText,
            _ => type.ToString(),
        };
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



    /// <summary>A parameter of a method that a delete call is made on.</summary>
    private sealed record DeletingParameter(string Method, int Index, string Name, string Delete);
}
