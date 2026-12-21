using System.Text.Json;
using System.Text.Json.Serialization;

namespace Wolfgang.Barefoot.Obe.Lookups;

/// <summary>
/// Reads what an in-page script handed back. The reading is strict: a member that is missing,
/// null where a text is required, unknown or of the wrong type means the page did not look as
/// expected, and is a <see cref="BookingSiteException"/> (Barefoot#85). Members are matched by
/// name, never by order.
/// </summary>
internal static class PageJson
{
    private static readonly JsonSerializerOptions Strict = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.Strict,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };



    /// <summary>
    /// Reads a script's answer.
    /// </summary>
    /// <typeparam name="T">What the script hands back.</typeparam>
    /// <param name="json">The answer.</param>
    /// <param name="what">What the script reads, for the error, for example <c>the room cards</c>.</param>
    /// <returns>What was read.</returns>
    /// <exception cref="BookingSiteException">The answer is missing or does not read as <typeparamref name="T"/>.</exception>
    public static T Read<T>(string? json, string what)
        where T : class
    {
        if (json is null)
        {
            throw new BookingSiteException($"The script that reads {what} returned nothing.");
        }

        T? read;

        try
        {
            read = JsonSerializer.Deserialize<T>(json, Strict);
        }
        catch (JsonException exception)
        {
            throw new BookingSiteException($"The script that reads {what} returned what does not read: {exception.Message}", exception);
        }

        return read ?? throw new BookingSiteException($"The script that reads {what} returned null.");
    }
}
