using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// One resort's part of a digest (DESIGN §9): the cheapest total, how it moved since the run
/// before, the room cards from cheapest to dearest, and how many more matched than are shown.
/// </summary>
public static class ResortSection
{
    /// <summary>
    /// The section of a resort that was looked up.
    /// </summary>
    /// <param name="name">The resort's name as the summary shows it.</param>
    /// <param name="matching">Every room option of the resort that passes the search's filters, in any order.</param>
    /// <param name="previousFromAmount">
    /// The cheapest total at the resort in the run before, or <see langword="null"/> when there is
    /// nothing to compare with.
    /// </param>
    /// <param name="maxRoomCount">The most room cards the section shows.</param>
    /// <param name="resultsUrl">The link that opens this resort's results.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxRoomCount"/> is below zero.</exception>
    public static DigestResort Of
    (
        string name,
        IReadOnlyList<DigestRoom> matching,
        decimal? previousFromAmount,
        int maxRoomCount,
        Uri resultsUrl
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(matching);
        ArgumentOutOfRangeException.ThrowIfNegative(maxRoomCount);
        ArgumentNullException.ThrowIfNull(resultsUrl);

        var cheapestFirst = matching
            .OrderBy(room => room.TotalAmount)
            .ThenBy(room => room.CheckIn)
            .ThenBy(room => room.RoomName, StringComparer.Ordinal)
            .ToList();
        decimal? fromAmount = cheapestFirst.Count == 0 ? null : cheapestFirst[0].TotalAmount;

        return new DigestResort
        (
            name,
            fromAmount,
            fromAmount - previousFromAmount,
            IsOffline: false,
            cheapestFirst
                .Take(maxRoomCount)
                .ToList(),
            Math.Max(0, cheapestFirst.Count - maxRoomCount),
            resultsUrl
        );
    }



    /// <summary>
    /// The section of a resort the booking site did not list on the day: no price, no rooms.
    /// </summary>
    /// <param name="name">The resort's name as the summary shows it.</param>
    /// <param name="resultsUrl">The link that opens this resort's results.</param>
    public static DigestResort Offline(string name, Uri resultsUrl)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(resultsUrl);

        return new DigestResort
        (
            name,
            FromAmount: null,
            ChangeAmount: null,
            IsOffline: true,
            [],
            MoreCount: 0,
            resultsUrl
        );
    }
}
