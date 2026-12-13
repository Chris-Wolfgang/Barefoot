using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Results;

/// <summary>
/// How the lists of the Results screen can be ordered (DESIGN §12, Results; ADR 0012 §5).
/// </summary>
public static class ResultLists
{
    /// <summary>The field of the run picker: the instant a run started.</summary>
    public const string CapturedUtc = "capturedUtc";



    /// <summary>The total of a row: the room with its cheapest airfare.</summary>
    public const string TotalAmount = "totalAmount";



    /// <summary>The room price of a row.</summary>
    public const string RoomAmount = "roomAmount";



    /// <summary>The check-in date of a row.</summary>
    public const string CheckIn = "checkIn";



    /// <summary>The resort's name of a row, whatever its case.</summary>
    public const string ResortName = "resortName";



    /// <summary>The airfare of a flight set's round trip.</summary>
    public const string FareAmount = "fareAmount";



    /// <summary>The fields the run picker can be ordered by.</summary>
    public static IReadOnlyList<string> RunFields { get; } = [CapturedUtc];



    /// <summary>The fields the rows of a run can be ordered by.</summary>
    public static IReadOnlyList<string> RowFields { get; } = [TotalAmount, RoomAmount, CheckIn, ResortName];



    /// <summary>The fields the round trips of a flight set can be ordered by.</summary>
    public static IReadOnlyList<string> FlightOptionFields { get; } = [FareAmount];



    /// <summary>The order of the run picker when the caller names none: the latest run first.</summary>
    public static PageSort LatestFirst { get; } = new(CapturedUtc, IsDescending: true);



    /// <summary>The order of the rows when the caller names none: the cheapest total first.</summary>
    public static PageSort CheapestFirst { get; } = new(TotalAmount, IsDescending: false);



    /// <summary>The order of a flight set's round trips when the caller names none: the cheapest first.</summary>
    public static PageSort CheapestFareFirst { get; } = new(FareAmount, IsDescending: false);
}
