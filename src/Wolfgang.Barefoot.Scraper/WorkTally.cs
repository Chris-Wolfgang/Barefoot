namespace Wolfgang.Barefoot.Scraper;

/// <summary>
/// The count of one kind of work a run reported.
/// </summary>
internal sealed class WorkTally
{
    /// <summary>How many results were reported, failed ones included.</summary>
    public int Reported { get; set; }



    /// <summary>How many of them were errors.</summary>
    public int Failed { get; set; }
}
