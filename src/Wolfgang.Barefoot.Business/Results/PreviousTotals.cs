namespace Wolfgang.Barefoot.Business.Results;

/// <summary>
/// The totals of the run before the one shown, by room, so that each row can say how its total
/// changed (DESIGN §12, Results).
/// </summary>
public sealed class PreviousTotals
{
    private readonly Dictionary<RoomKey, decimal>? _totals;



    private PreviousTotals(Dictionary<RoomKey, decimal>? totals)
    {
        _totals = totals;
    }



    /// <summary>
    /// The totals of a search that has no previous run: every change is <see cref="ResultChange.None"/>.
    /// </summary>
    public static PreviousTotals NoPreviousRun { get; } = new(totals: null);



    /// <summary>
    /// The totals of the previous run.
    /// </summary>
    /// <param name="totals">
    /// Every room the previous run found for the search, with its total. A room listed more than
    /// once counts with its lowest total.
    /// </param>
    public static PreviousTotals Of(IEnumerable<KeyValuePair<RoomKey, decimal>> totals)
    {
        ArgumentNullException.ThrowIfNull(totals);

        var lowest = new Dictionary<RoomKey, decimal>();

        foreach (var (room, amount) in totals)
        {
            lowest[room] = lowest.TryGetValue(room, out var known)
                ? Math.Min(known, amount)
                : amount;
        }

        return new PreviousTotals(lowest);
    }



    /// <summary>
    /// How a total of the run shown compares with the previous run's.
    /// </summary>
    /// <param name="room">The room the total is for.</param>
    /// <param name="totalAmount">The total of the run shown.</param>
    public ResultChange ChangeOf(RoomKey room, decimal totalAmount)
    {
        if (_totals is null)
        {
            return ResultChange.None;
        }

        return _totals.TryGetValue(room, out var before)
            ? ResultChange.Since(totalAmount, before)
            : ResultChange.Since(totalAmount, previousAmount: null);
    }
}
