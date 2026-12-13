using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Extensions.IComparable;

namespace Wolfgang.Barefoot.Core.Settings;

/// <summary>
/// The settings of the Results screen (ADR 0011 §10).
/// </summary>
public static class ResultSettings
{
    /// <summary>
    /// How many round trips one page of a flight set's options holds when the caller asks for no
    /// size (DESIGN §6; ADR 0012 §5).
    /// </summary>
    public static readonly SettingKey<int> FlightOptionsPageSize = new
    (
        "results.flight_options_page_size",
        10,
        "How many round trips one page of a departure airport's flight options holds.",
        value => value.IsInRange(1, 50) ? null : "A page of flight options holds between 1 and 50 round trips."
    );
}
