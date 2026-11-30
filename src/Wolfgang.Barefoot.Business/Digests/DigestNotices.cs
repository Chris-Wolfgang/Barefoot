using System.Globalization;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// The sentences a digest uses for what did not go as asked (DESIGN §9; Barefoot#103): a resort
/// that was skipped, and how many lookups completed. A digest says how many, never why.
/// </summary>
public static class DigestNotices
{
    /// <summary>
    /// The sentence for a resort the booking site did not list on the day, for the part of the
    /// digest the reader must not miss.
    /// </summary>
    /// <param name="resortName">The resort's name.</param>
    public static string OfflineResort(string resortName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resortName);

        return $"{resortName} is offline on the booking site and was skipped. It stays in your search.";
    }



    /// <summary>
    /// The line of "What was searched" that says how much of the search completed.
    /// </summary>
    /// <param name="roomsDoneCount">How many of the search's room lookups are done.</param>
    /// <param name="roomsCount">How many room lookups the search wanted.</param>
    /// <param name="flightsDoneCount">How many of the search's flight lookups are done.</param>
    /// <param name="flightsCount">How many flight lookups the search wanted; zero without flights.</param>
    /// <exception cref="ArgumentOutOfRangeException">A count is below zero, or more is done than was wanted.</exception>
    public static string Completion
    (
        int roomsDoneCount,
        int roomsCount,
        int flightsDoneCount,
        int flightsCount
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegative(roomsDoneCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(roomsDoneCount, roomsCount);
        ArgumentOutOfRangeException.ThrowIfNegative(flightsDoneCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(flightsDoneCount, flightsCount);

        var rooms = Part(roomsDoneCount, roomsCount, "room");

        return flightsCount == 0
            ? $"{rooms} completed."
            : $"{rooms} and {Part(flightsDoneCount, flightsCount, "flight")} completed.";
    }



    private static string Part(int doneCount, int count, string kind)
    {
        var noun = count == 1 ? "lookup" : "lookups";

        return string.Create(CultureInfo.InvariantCulture, $"{doneCount} of {count} {kind} {noun}");
    }
}
