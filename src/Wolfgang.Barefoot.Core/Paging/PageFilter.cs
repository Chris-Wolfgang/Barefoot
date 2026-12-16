using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Wolfgang.Barefoot.Core.Paging;

/// <summary>
/// What narrows a list, as a short fingerprint that a cursor carries (ADR 0012 §5): the text found,
/// a status, an owner, the search or run the list belongs to. A cursor is refused under other
/// filters, as it is under another sort, because the position and total it carries were counted
/// for the list it was issued from.
/// </summary>
/// <remarks>
/// The fingerprint is a hash, so the cursor stays short whatever text was found, and it holds
/// nothing a caller could read back. Like the rest of the cursor it is not signed: a caller who
/// alters it gets a page of rows they may see anyway, or a refusal.
/// </remarks>
public static class PageFilter
{
    /// <summary>
    /// The fingerprint of a list that nothing narrows. A cursor issued before cursors carried a
    /// fingerprint reads as this one.
    /// </summary>
    public const string None = "";

    /// <summary>
    /// The number of bytes of the hash kept: enough that two different sets of filters do not
    /// share a fingerprint by chance, few enough to keep the cursor short.
    /// </summary>
    private const int KeptBytes = 12;

    /// <summary>
    /// The fingerprint of the filters given, in the order given.
    /// </summary>
    /// <param name="parts">
    /// Each filter as invariant text, or <see langword="null"/> when it is not set. A list passes
    /// the same filters in the same order every time.
    /// </param>
    /// <returns>Short text that differs when any part differs.</returns>
    public static string Of(params ReadOnlySpan<string?> parts)
    {
        var text = new StringBuilder();

        // Each part is written as its length and then its text, and a part that is not set as a
        // single '-', so no two different lists of parts write the same text: ("ab", "c") and
        // ("a", "bc") differ, and so do a missing part and an empty one.
        foreach (var part in parts)
        {
            if (part is null)
            {
                text.Append('-');
            }
            else
            {
                text
                    .Append(part.Length.ToString(CultureInfo.InvariantCulture))
                    .Append(':')
                    .Append(part);
            }
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()));

        return Base64Url.EncodeToString(hash.AsSpan(0, KeptBytes));
    }
}
