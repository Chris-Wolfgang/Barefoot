using System.Globalization;
using System.Reflection;
using System.Text;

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



    /// <summary>
    /// The catalogue of errors as Markdown: the content of <c>docs/api/errors.md</c>. Lines end in a
    /// line feed and the text does not depend on the machine's culture.
    /// </summary>
    public static string ToMarkdown()
    {
        return ToMarkdown(typeof(ErrorCodes).Assembly.GetExportedTypes());
    }



    /// <summary>
    /// The catalogue of the error codes some types define, as Markdown: one section per static class
    /// that declares a code, the sections ordered by class name and the codes in each by name.
    /// </summary>
    /// <param name="types">The types to read. Only static classes are looked at.</param>
    /// <exception cref="InvalidOperationException">Two of the codes have the same name.</exception>
    internal static string ToMarkdown(IReadOnlyCollection<Type> types)
    {
        _ = Of(types);

        var sections = types
            .Select(type => (Type: type, Codes: Of([type])))
            .Where(section => section.Codes.Count > 0)
            .OrderBy(section => section.Type.Name, StringComparer.Ordinal);

        var text = new StringBuilder();

        text.Append("# Error codes\n\n");
        text.Append("Generated from the `ErrorCode` fields of `Wolfgang.Barefoot.Core` by `ErrorCodes.ToMarkdown()`. Do not\n");
        text.Append("edit this file by hand; change the code and run `scripts/Update-GeneratedDocs.ps1`. A test fails when the\n");
        text.Append("two differ.\n\n");
        text.Append("Every error the API answers with is `application/problem+json` (ADR 0012). Its `type` points at the\n");
        text.Append("row of its code here; its `code`, `status` and `severity` are the first three columns; and its `detail`\n");
        text.Append("is the message with the placeholders filled in. The codes are grouped by the class that declares them.\n");

        foreach (var section in sections)
        {
            text.Append(CultureInfo.InvariantCulture, $"\n## {section.Type.Name}\n\n");
            text.Append("| Code | Status | Severity | Message |\n");
            text.Append("|---|---|---|---|\n");

            foreach (var code in section.Codes)
            {
                text.Append
                (
                    CultureInfo.InvariantCulture,
                    $"| <a id=\"{code.Anchor}\"></a>`{code.Name}` | {code.Status} | {Problems.NameOf(code.Severity)} | {code.Template.Replace("|", "\\|", StringComparison.Ordinal)} |\n"
                );
            }
        }

        return text.ToString();
    }
}
