using System.Reflection;

namespace Wolfgang.Barefoot.Core.Keys;

/// <summary>
/// Every <see cref="ErrorCode"/> the application defines, in one list (ADR 0012 §1). The catalogue of
/// errors is written from it, and a host reads it when it starts, so that a code with a bad name or
/// template stops the program then and not while an error is being reported.
/// </summary>
/// <remarks>
/// A code belongs to the list by being a <see langword="public"/> <see langword="static"/> field of a
/// <see langword="public"/> <see langword="static"/> class of <c>Core</c>. Nothing else registers it.
/// </remarks>
public static class ErrorCodes
{
    /// <summary>Every error code of <c>Core</c>, ordered by name.</summary>
    public static IReadOnlyList<ErrorCode> All { get; } = Of(typeof(ErrorCodes).Assembly.GetExportedTypes());



    /// <summary>
    /// The code with a name, or <see langword="null"/> when no code has it.
    /// </summary>
    /// <param name="name">The name, for example <c>run.not_found</c>.</param>
    public static ErrorCode? Named(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return All.FirstOrDefault(code => string.Equals(code.Name, name, StringComparison.Ordinal));
    }



    /// <summary>
    /// The error codes some types define, ordered by name.
    /// </summary>
    /// <param name="types">The types to read. Only static classes are looked at.</param>
    /// <exception cref="InvalidOperationException">Two of the codes have the same name.</exception>
    public static IReadOnlyList<ErrorCode> Of(IEnumerable<Type> types)
    {
        ArgumentNullException.ThrowIfNull(types);

        var codes = types
            .Where(type => type is { IsAbstract: true, IsSealed: true })
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(field => field.FieldType == typeof(ErrorCode))
            .Select(field => field.GetValue(obj: null))
            .OfType<ErrorCode>()
            .OrderBy(code => code.Name, StringComparer.Ordinal)
            .ToList();

        var repeated = codes
            .GroupBy(code => code.Name, StringComparer.Ordinal)
            .FirstOrDefault(sameName => sameName.Count() > 1);

        if (repeated is not null)
        {
            throw new InvalidOperationException($"The error code '{repeated.Key}' is defined more than once.");
        }

        return codes;
    }
}
