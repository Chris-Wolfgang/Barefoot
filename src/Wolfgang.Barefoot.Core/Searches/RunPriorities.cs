namespace Wolfgang.Barefoot.Core.Searches;

/// <summary>
/// The run order each <see cref="RunPriority"/> is stored as (DESIGN §4; Barefoot#72): Low,
/// Below normal, Normal, Above normal and High are 1, 25, 50, 75 and 99. A higher run order runs
/// first; searches with the same run order run in the order they were created.
/// </summary>
public static class RunPriorities
{
    /// <summary>The run order of each priority, from <see cref="RunPriority.Low"/> to <see cref="RunPriority.High"/>.</summary>
    private static readonly int[] Orders =
    [
        SearchValidator.LowestRunOrder,
        25,
        SearchValidator.NormalRunOrder,
        75,
        SearchValidator.HighestRunOrder,
    ];



    /// <summary>
    /// The run order a priority is stored as.
    /// </summary>
    /// <param name="priority">The priority as edited.</param>
    /// <exception cref="ArgumentOutOfRangeException">The priority is not one of the five.</exception>
    public static int OrderOf(RunPriority priority)
    {
        if (!Enum.IsDefined(priority))
        {
            throw new ArgumentOutOfRangeException(nameof(priority), priority, "A run priority is one of the five steps from Low to High.");
        }

        return Orders[(int)priority];
    }



    /// <summary>
    /// The priority a stored run order is edited as: the highest step whose run order it reaches.
    /// The five stored values give their own step back; any other value, which the editor never
    /// stores, gives the step below it.
    /// </summary>
    /// <param name="runOrder">The stored run order, 1 to 99.</param>
    public static RunPriority PriorityOf(int runOrder)
    {
        var step = Array.FindLastIndex(Orders, order => order <= runOrder);

        return (RunPriority)Math.Max(step, 0);
    }
}
