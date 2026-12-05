using System.Reflection;

namespace Wolfgang.Barefoot.Tests.Architecture.Rules;

/// <summary>
/// The conventions that are read from compiled code: no <see cref="DateTime"/> on a public surface, and
/// conversion methods only in the layer the conventions name.
/// </summary>
internal static class CompiledCodeRules
{
    private const BindingFlags Declared =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;



    /// <summary>
    /// Which assembly may define each conversion method (ADR 0002 §3). No other assembly defines one.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> ConversionHomes =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["ToDto"] = "Wolfgang.Barefoot.Business",
            ["FromDto"] = "Wolfgang.Barefoot.Business",
            ["ToEntity"] = "Wolfgang.Barefoot.Data",
            ["FromEntity"] = "Wolfgang.Barefoot.Data",
        };



    /// <summary>
    /// One line per property, field, method return, parameter or constructor parameter that code outside
    /// the assembly can reach and whose type is <see cref="DateTime"/> or contains it, sorted. A member is
    /// reachable when it is public, or when it is protected and its type can be derived from. An operator
    /// is a method like any other: <c>op_Implicit()</c> is a conversion to <see cref="DateTime"/>.
    /// </summary>
    public static IReadOnlyList<string> DateTimeExposuresIn(IEnumerable<Assembly> assemblies)
    {
        return assemblies
            .SelectMany(assembly => assembly.GetExportedTypes())
            .SelectMany(DateTimeExposuresOf)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();
    }



    /// <summary>
    /// One line per conversion method defined outside its home assembly, as
    /// <c>assembly: type.method belongs in home</c>, sorted.
    /// </summary>
    public static IReadOnlyList<string> MisplacedConversionsIn(IEnumerable<Assembly> assemblies)
    {
        return assemblies
            .SelectMany
            (
                assembly => assembly
                    .GetTypes()
                    .SelectMany(type => type.GetMethods(Declared))
                    .Where
                    (
                        method => ConversionHomes.TryGetValue(method.Name, out var home)
                            && !string.Equals(home, assembly.GetName().Name, StringComparison.Ordinal)
                    )
                    .Select(method => $"{assembly.GetName().Name}: {method.DeclaringType!.FullName}.{method.Name} belongs in {ConversionHomes[method.Name]}")
            )
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();
    }



    private static IEnumerable<string> DateTimeExposuresOf(Type type)
    {
        var properties = type
            .GetProperties(Declared)
            .ToList();

        var accessors = properties
            .SelectMany(property => property.GetAccessors(nonPublic: true))
            .ToHashSet();

        var methods = type
            .GetMethods(Declared)
            .Where(method => IsReachable(method, type) && !accessors.Contains(method))
            .ToList();

        return properties
            .Where
            (
                property => ContainsDateTime(property.PropertyType)
                    && property.GetAccessors(nonPublic: true).Any(accessor => IsReachable(accessor, type))
            )
            .Select(property => $"{type.FullName}.{property.Name}")
            .Concat
            (
                type
                    .GetFields(Declared)
                    .Where(field => IsReachable(field, type) && ContainsDateTime(field.FieldType))
                    .Select(field => $"{type.FullName}.{field.Name}")
            )
            .Concat
            (
                methods
                    .Where(method => ContainsDateTime(method.ReturnType))
                    .Select(method => $"{type.FullName}.{method.Name}()")
            )
            .Concat
            (
                methods.SelectMany
                (
                    method => method
                        .GetParameters()
                        .Where(parameter => ContainsDateTime(parameter.ParameterType))
                        .Select(parameter => $"{type.FullName}.{method.Name}({parameter.Name})")
                )
            )
            .Concat
            (
                type
                    .GetConstructors(Declared)
                    .Where(constructor => IsReachable(constructor, type))
                    .SelectMany(constructor => constructor.GetParameters())
                    .Where(parameter => ContainsDateTime(parameter.ParameterType))
                    .Select(parameter => $"{type.FullName}..ctor({parameter.Name})")
            );
    }



    /// <summary>
    /// Whether code outside the assembly can reach a member of an exported type: it is public, or it is
    /// protected (alone or together with internal) and the type is not sealed.
    /// </summary>
    private static bool IsReachable(MethodBase member, Type type)
    {
        return member.IsPublic || ((member.IsFamily || member.IsFamilyOrAssembly) && !type.IsSealed);
    }



    private static bool IsReachable(FieldInfo field, Type type)
    {
        return field.IsPublic || ((field.IsFamily || field.IsFamilyOrAssembly) && !type.IsSealed);
    }



    private static bool ContainsDateTime(Type type)
    {
        if (type == typeof(DateTime))
        {
            return true;
        }

        if (type.HasElementType)
        {
            return ContainsDateTime(type.GetElementType()!);
        }

        return type.IsGenericType && type.GetGenericArguments().Any(ContainsDateTime);
    }
}
