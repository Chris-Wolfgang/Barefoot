using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Wolfgang.Barefoot.Core.Paging;

/// <summary>
/// Where a page of a list starts (ADR 0012 §5): the row it continues from, under which sort, and
/// the position and total that were counted when the list was first asked for. A caller sees it
/// only as an opaque text and sends it back unchanged.
/// </summary>
/// <remarks>
/// The text is not signed. A caller who alters it gets another page of rows they may see anyway,
/// or a refusal; whose rows a list shows never comes from the cursor.
/// </remarks>
public sealed record PageCursor
{
    /// <summary>The sort the cursor was issued under (<see cref="PageSort.Text"/>). It is refused under another.</summary>
    public required string Sort { get; init; }

    /// <summary>Whether the page ends before the row (a previous page); otherwise it starts after it.</summary>
    public required bool IsBefore { get; init; }

    /// <summary>The value of the sort field in the row the page continues from, as invariant text.</summary>
    public required string SortValue { get; init; }

    /// <summary>The id of the row the page continues from; it breaks ties in the sort field.</summary>
    public required Guid RowId { get; init; }

    /// <summary>
    /// A position in the whole list: for an <c>after</c> cursor, that of the first row of the page
    /// it opens; for a <c>before</c> cursor, that of the row it continues from, so that the page it
    /// opens can be placed whatever its size.
    /// </summary>
    public required int FirstItemIndex { get; init; }

    /// <summary>The number of rows the list had when it was first asked for.</summary>
    public required int TotalCount { get; init; }

    /// <summary>
    /// The fingerprint of the filters the cursor was issued under (<see cref="PageFilter"/>). It is
    /// refused under others. A cursor that carries none reads as <see cref="PageFilter.None"/>.
    /// </summary>
    public string Filter { get; init; } = PageFilter.None;



    /// <summary>
    /// The cursor as the opaque text a caller carries.
    /// </summary>
    public string Encode()
    {
        var wire = new Wire(Sort, IsBefore, SortValue, RowId, FirstItemIndex, TotalCount, Filter);

        return Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(wire));
    }



    /// <summary>
    /// Reads a cursor a caller sent back.
    /// </summary>
    /// <param name="text">What the caller sent.</param>
    /// <param name="cursor">The cursor.</param>
    /// <returns>
    /// <see langword="false"/> when the text is not a cursor this API issued: it is a malformed
    /// request.
    /// </returns>
    public static bool TryDecode(string? text, [NotNullWhen(true)] out PageCursor? cursor)
    {
        cursor = null;

        if (string.IsNullOrWhiteSpace(text) || !Base64Url.IsValid(text))
        {
            return false;
        }

        Wire? wire;

        try
        {
            wire = JsonSerializer.Deserialize<Wire>(Base64Url.DecodeFromChars(text));
        }
        catch (JsonException)
        {
            return false;
        }

        if (wire is not { S: not null, V: not null, I: >= 0, N: >= 0 })
        {
            return false;
        }

        cursor = new PageCursor
        {
            Sort = wire.S,
            IsBefore = wire.B,
            SortValue = wire.V,
            RowId = wire.R,
            FirstItemIndex = wire.I,
            TotalCount = wire.N,
            Filter = wire.F ?? PageFilter.None,
        };

        return true;
    }



    /// <summary>
    /// The cursor as it is written into the text, with short names to keep the text short.
    /// </summary>
    private sealed record Wire
    (
        string? S,
        bool B,
        string? V,
        Guid R,
        int I,
        int N,
        string? F
    );
}
