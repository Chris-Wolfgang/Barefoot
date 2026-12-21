using System.Text;
using System.Text.Json;

namespace Wolfgang.Barefoot.Obe.Catalog;

/// <summary>
/// Finds the flat JSON objects a page carries in its own scripts (docs/API-NOTES.md, "Catalogs"). The
/// page writes them inside script strings, so they come escaped once for each string they sit in;
/// that escaping is taken off before an object is parsed.
/// </summary>
/// <remarks>
/// The page is scanned once, from left to right, with no regular expression: an object is the text
/// from a <c>{</c> to the next <c>}</c> with no brace between them. Text that does not parse as a
/// JSON object is not an object and is passed over.
/// </remarks>
internal static class EmbeddedObjects
{
    private static readonly IReadOnlyDictionary<string, string> None = new Dictionary<string, string>(StringComparer.Ordinal);



    /// <summary>
    /// Finds every flat object that has a given property.
    /// </summary>
    /// <param name="page">The page's markup.</param>
    /// <param name="property">The name of the property an object must have.</param>
    /// <returns>
    /// The string properties of each such object, in page order. Properties that are not strings
    /// are left out.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    internal static IReadOnlyList<IReadOnlyDictionary<string, string>> Having(string page, string property)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(property);

        var found = new List<IReadOnlyDictionary<string, string>>();

        // Stryker disable once Unary : before the first brace no text from a later start to a closing brace can parse as an object, so any start that is not a brace is passed over alike.
        var open = -1;

        for (var index = 0; index < page.Length; index++)
        {
            if (page[index] == '{')
            {
                open = index;
            }
            else if (page[index] == '}' && open >= 0)
            {
                var text = page.Substring(open, index - open + 1);
                open = -1;

                // Stryker disable once Statement,Block : this only spares parsing text that cannot have the property; parsed, it is passed over all the same.
                if (!text.Contains(property, StringComparison.Ordinal))
                {
                    continue;
                }

                var strings = StringsOf(Unescaped(text));

                if (strings.ContainsKey(property))
                {
                    found.Add(strings);
                }
            }
        }

        return found;
    }



    /// <summary>
    /// Reads a property's text, trimmed.
    /// </summary>
    /// <param name="found">An object's string properties.</param>
    /// <param name="property">The property.</param>
    /// <param name="text">The text, trimmed, or empty when the object has no such property.</param>
    /// <returns><see langword="true"/> when the text is not empty.</returns>
    internal static bool TryGetText(IReadOnlyDictionary<string, string> found, string property, out string text)
    {
        text = found.TryGetValue(property, out var value)
            ? value.Trim()
            : string.Empty;

        return text.Length > 0;
    }



    /// <summary>
    /// Takes off the escaping of the script strings an object was written into: one level for each
    /// string it sits in, until its first property name starts with a plain quote.
    /// </summary>
    /// <param name="text">The object as the page writes it, from its <c>{</c> to its <c>}</c>.</param>
    /// <returns>The object as JSON.</returns>
    internal static string Unescaped(string text)
    {
        var plain = text;

        while (plain.Length > 1 && plain[1] == '\\')
        {
            plain = OneLevelOff(plain);
        }

        return plain;
    }



    /// <summary>
    /// Takes off one level of escaping: a backslash and the character after it become that character.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text with one level of escaping taken off.</returns>
    private static string OneLevelOff(string text)
    {
        var plain = new StringBuilder(text.Length);

        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] == '\\' && index + 1 < text.Length)
            {
                index++;
            }

            plain.Append(text[index]);
        }

        return plain.ToString();
    }



    /// <summary>
    /// Reads an object's string properties.
    /// </summary>
    /// <param name="json">The object as JSON.</param>
    /// <returns>Its string properties, or none when the text is not JSON.</returns>
    private static IReadOnlyDictionary<string, string> StringsOf(string json)
    {
        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return None;
        }

        using (document)
        {
            var strings = new Dictionary<string, string>(StringComparer.Ordinal);

            // The text runs from a brace to a brace, so whatever parses is an object.
            foreach (var member in document.RootElement.EnumerateObject())
            {
                if (member.Value.ValueKind == JsonValueKind.String)
                {
                    strings[member.Name] = member.Value.GetString()!;
                }
            }

            return strings;
        }
    }
}
