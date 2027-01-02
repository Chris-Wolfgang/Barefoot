using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Wolfgang.Barefoot.Tests.Architecture.Scanning;

namespace Wolfgang.Barefoot.Tests.Architecture.Rules;

/// <summary>
/// The test conventions that can be read from source: how a test is named, where process-wide state may
/// be changed, and where test doubles live. Each rule reads syntax only, so it needs no reference to the
/// project it checks.
/// </summary>
internal static class TestSourceRules
{
    private static readonly Regex TestName = new
    (
        @"\A[A-Z][A-Za-z0-9]*_when_[A-Za-z0-9]+(?:_[A-Za-z0-9]+)+\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking
    );

    private static readonly Regex DoubleName = new
    (
        @"\A(?:Fake|Stub|Mock)[A-Z0-9].*\z|\A.*(?:Fake|Stub|Mock|Double)\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking
    );



    /// <summary>The directory of the shared test kit, the one home of test doubles.</summary>
    public const string TestKitDirectory = "tests/Wolfgang.Barefoot.TestKit/";



    /// <summary>The directory of the production code, where the ports a double stands in for are declared.</summary>
    public const string ProductionDirectory = "src/";



    /// <summary>
    /// Interfaces and base classes of a package that a test may need a double of. A package's type is
    /// not declared under <c>src/</c>, so it is named here: <c>IAuditUserProvider</c> says who a change
    /// is made for (<c>Wolfgang.AuditTrail.Abstractions</c>), and <c>Data</c> implements it twice; the
    /// rest are the package types the test kit already doubles (<c>RecordingErrorBoundaryLogger</c>,
    /// <c>RecordingHttpHandler</c>, <c>RecordingLogger</c>, <c>RecordingLoggerProvider</c> and
    /// <c>RecordingTokenAcquisition</c>), so a second double of one is reported whatever it is called.
    /// </summary>
    public static readonly IReadOnlyList<string> PackagePorts =
    [
        "HttpMessageHandler",
        "IAuditUserProvider",
        "IErrorBoundaryLogger",
        "ILogger",
        "ILoggerProvider",
        "ITokenAcquisition",
    ];



    /// <summary>
    /// Calls and assignments that change state every test in the process shares.
    /// <c>CultureInfo.CurrentCulture</c> is not here: it flows with the test's own execution context.
    /// </summary>
    public static readonly IReadOnlyList<string> ProcessWideState =
    [
        "Console.SetError",
        "Console.SetIn",
        "Console.SetOut",
        "CultureInfo.DefaultThreadCurrentCulture",
        "CultureInfo.DefaultThreadCurrentUICulture",
        "Directory.SetCurrentDirectory",
        "Environment.CurrentDirectory",
        "Environment.ExitCode",
        "Environment.SetEnvironmentVariable",
    ];



    /// <summary>
    /// One line per test whose name is not <c>MethodUnderTest_when_condition_expected_result</c>, as
    /// <c>path: name</c>, sorted.
    /// </summary>
    public static IReadOnlyList<string> MisnamedTestsIn(IEnumerable<SourceFile> sources)
    {
        return sources
            .SelectMany
            (
                source => MethodsIn(source)
                    .Where(IsTest)
                    .Select(method => method.Identifier.ValueText)
                    .Where(name => !TestName.IsMatch(name))
                    .Select(name => $"{source.Path}: {name}")
            )
            .Order(StringComparer.Ordinal)
            .ToList();
    }



    /// <summary>
    /// One line per class that changes process-wide state without being in a collection that runs alone,
    /// as <c>path: class changes what</c>, sorted. A collection definition applies only to its own
    /// assembly, so a class is matched only against the definitions in its own test project
    /// (<see cref="ProjectOf"/>).
    /// </summary>
    public static IReadOnlyList<string> UnserializedStateChangesIn(IReadOnlyCollection<SourceFile> sources)
    {
        var serialized = sources
            .SelectMany
            (
                source => ClassesIn(source)
                    .SelectMany(type => AttributesOf(type, "CollectionDefinition"))
                    .Where(attribute => attribute.ToString().Replace(" ", string.Empty, StringComparison.Ordinal).Contains("DisableParallelization=true", StringComparison.Ordinal))
                    .Select(attribute => ProjectOf(source.Path) + "|" + FirstArgument(attribute))
            )
            .ToHashSet(StringComparer.Ordinal);

        return sources
            .SelectMany
            (
                source => ClassesIn(source)
                    .Where(type => !AttributesOf(type, "Collection").Select(FirstArgument).Any(name => serialized.Contains(ProjectOf(source.Path) + "|" + name)))
                    .SelectMany(type => StateChangesIn(type).Select(change => $"{source.Path}: {type.Identifier.ValueText} changes {change}"))
            )
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();
    }



    /// <summary>
    /// The names of the ports a test double can stand in for: every interface declared in
    /// <paramref name="productionSources"/>, and <see cref="PackagePorts"/>. Sorted.
    /// </summary>
    /// <param name="productionSources">The C# files under <see cref="ProductionDirectory"/>.</param>
    public static IReadOnlyList<string> PortsIn(IEnumerable<SourceFile> productionSources)
    {
        return productionSources
            .SelectMany
            (
                source => CSharpSyntaxTree
                    .ParseText(source.Text)
                    .GetRoot()
                    .DescendantNodes()
                    .OfType<InterfaceDeclarationSyntax>()
                    .Select(port => port.Identifier.ValueText)
            )
            .Concat(PackagePorts)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();
    }



    /// <summary>
    /// One line per test double defined or built outside the test kit, as <c>path: what</c>, sorted:
    /// a class, record or struct that is named as a double, that implements one of
    /// <paramref name="ports"/> whatever it is called, or that derives from a clock; and a fake clock
    /// constructed directly, by <c>new FakeTimeProvider(…)</c> or by <c>new(…)</c> where the variable,
    /// field or property it initializes is declared as one.
    /// </summary>
    /// <param name="sources">The C# files under <c>tests/</c>.</param>
    /// <param name="ports">The names of the interfaces a double stands in for (<see cref="PortsIn"/>).</param>
    public static IReadOnlyList<string> DoublesOutsideTheKitIn(IEnumerable<SourceFile> sources, IReadOnlyCollection<string> ports)
    {
        return sources
            .Where(source => !source.Path.StartsWith(TestKitDirectory, StringComparison.Ordinal))
            .SelectMany
            (
                source => TypesIn(source)
                    .SelectMany(type => DoubleProblemsIn(type, ports))
                    .Concat(DirectClocksIn(source))
                    .Select(problem => $"{source.Path}: {problem}")
            )
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();
    }



    /// <summary>
    /// The test project a repository-relative path belongs to: its first two segments, for example
    /// <c>tests/Wolfgang.Barefoot.Admin.Tests.Unit</c>.
    /// </summary>
    private static string ProjectOf(string path)
    {
        return string.Join('/', path.Split('/').Take(2));
    }



    private static IEnumerable<MethodDeclarationSyntax> MethodsIn(SourceFile source)
    {
        return CSharpSyntaxTree
            .ParseText(source.Text)
            .GetRoot()
            .DescendantNodes()
            .OfType<MethodDeclarationSyntax>();
    }



    private static IEnumerable<ClassDeclarationSyntax> ClassesIn(SourceFile source)
    {
        return CSharpSyntaxTree
            .ParseText(source.Text)
            .GetRoot()
            .DescendantNodes()
            .OfType<ClassDeclarationSyntax>();
    }



    /// <summary>
    /// Every class, record, struct and interface declared in a file.
    /// </summary>
    private static IEnumerable<TypeDeclarationSyntax> TypesIn(SourceFile source)
    {
        return CSharpSyntaxTree
            .ParseText(source.Text)
            .GetRoot()
            .DescendantNodes()
            .OfType<TypeDeclarationSyntax>();
    }



    private static bool IsTest(MethodDeclarationSyntax method)
    {
        return method
            .AttributeLists
            .SelectMany(list => list.Attributes)
            .Select(SimpleName)
            .Any(name => name.EndsWith("Fact", StringComparison.Ordinal) || name.EndsWith("Theory", StringComparison.Ordinal));
    }



    private static IEnumerable<AttributeSyntax> AttributesOf(ClassDeclarationSyntax type, string name)
    {
        return type
            .AttributeLists
            .SelectMany(list => list.Attributes)
            .Where(attribute => string.Equals(SimpleName(attribute), name, StringComparison.Ordinal));
    }



    /// <summary>
    /// The attribute's name without namespace and without the <c>Attribute</c> suffix.
    /// </summary>
    private static string SimpleName(AttributeSyntax attribute)
    {
        var name = attribute.Name.ToString();
        name = name[(name.LastIndexOf('.') + 1)..];

        return name.EndsWith("Attribute", StringComparison.Ordinal) ? name[..^"Attribute".Length] : name;
    }



    private static string FirstArgument(AttributeSyntax attribute)
    {
        return attribute.ArgumentList?.Arguments.FirstOrDefault()?.Expression.ToString() ?? string.Empty;
    }



    private static IEnumerable<string> StateChangesIn(ClassDeclarationSyntax type)
    {
        var calls = type
            .DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Select(call => call.Expression.ToString());

        var assignments = type
            .DescendantNodes()
            .OfType<AssignmentExpressionSyntax>()
            .Select(assignment => assignment.Left.ToString());

        return calls
            .Concat(assignments)
            .SelectMany(text => ProcessWideState.Where(state => string.Equals(text, state, StringComparison.Ordinal) || text.EndsWith("." + state, StringComparison.Ordinal)));
    }



    private static IEnumerable<string> DoubleProblemsIn(TypeDeclarationSyntax type, IReadOnlyCollection<string> ports)
    {
        var name = type.Identifier.ValueText;
        if (DoubleName.IsMatch(name))
        {
            yield return $"{name} is named as a test double";
        }

        var bases = (type.BaseList?.Types.Select(baseType => SimpleTypeName(baseType.Type)) ?? []).ToList();
        if (bases.Any(baseType => baseType.EndsWith("TimeProvider", StringComparison.Ordinal)))
        {
            yield return $"{name} derives from a clock";
        }

        foreach (var port in bases.Where(baseType => ports.Contains(baseType, StringComparer.Ordinal)))
        {
            yield return $"{name} implements {port}, which makes it a test double";
        }
    }



    /// <summary>
    /// A type's own name: without its namespace, its alias and its type arguments.
    /// </summary>
    private static string SimpleTypeName(TypeSyntax type)
    {
        var name = type.ToString();
        var arguments = name.IndexOf('<', StringComparison.Ordinal);
        name = arguments < 0 ? name : name[..arguments];

        return name[(name.LastIndexOfAny(['.', ':']) + 1)..].Trim();
    }



    private static IEnumerable<string> DirectClocksIn(SourceFile source)
    {
        var nodes = CSharpSyntaxTree
            .ParseText(source.Text)
            .GetRoot()
            .DescendantNodes()
            .ToList();

        var named = nodes
            .OfType<ObjectCreationExpressionSyntax>()
            .Select(creation => creation.Type.ToString());

        var targetTyped = nodes
            .OfType<ImplicitObjectCreationExpressionSyntax>()
            .Select(DeclaredTypeOf);

        return named
            .Concat(targetTyped)
            .Where(type => type.TrimEnd('?').EndsWith("FakeTimeProvider", StringComparison.Ordinal))
            .Select(_ => "constructs FakeTimeProvider instead of asking TestClock");
    }



    /// <summary>
    /// The type a <c>new(…)</c> without a type name takes from the declaration it initializes: a local, a
    /// field or a property. Empty when it is anything else (an argument, an assignment, a return), which
    /// syntax alone cannot type.
    /// </summary>
    private static string DeclaredTypeOf(ImplicitObjectCreationExpressionSyntax creation)
    {
        return creation.Parent?.Parent switch
        {
            VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } => declaration.Type.ToString(),
            PropertyDeclarationSyntax property => property.Type.ToString(),
            _ => string.Empty,
        };
    }
}
