using System.Runtime.InteropServices;

namespace Wolfgang.Barefoot.Business.Results;

/// <summary>
/// How a total compares with the previous run's total for the same resort, room and check-in
/// (DESIGN §12, Results).
/// </summary>
/// <param name="Amount">
/// The total less the previous total: negative is cheaper, zero unchanged. It is
/// <see langword="null"/> when there is nothing to compare with.
/// </param>
/// <param name="IsNew">
/// Whether there was a previous run and it had no such room: the row reads "new this run".
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct ResultChange(decimal? Amount, bool IsNew)
{
    /// <summary>
    /// The change of a row when the search has no previous run: nothing to compare with, and
    /// nothing is new either, because every row would be.
    /// </summary>
    public static ResultChange None => new(Amount: null, IsNew: false);



    /// <summary>
    /// The change of a total against the previous run.
    /// </summary>
    /// <param name="totalAmount">The total of this run.</param>
    /// <param name="previousAmount">
    /// The previous run's total for the same resort, room and check-in, or <see langword="null"/>
    /// when the previous run had no such room.
    /// </param>
    public static ResultChange Since(decimal totalAmount, decimal? previousAmount)
    {
        return previousAmount is { } before
            ? new ResultChange(totalAmount - before, IsNew: false)
            : new ResultChange(Amount: null, IsNew: true);
    }
}
