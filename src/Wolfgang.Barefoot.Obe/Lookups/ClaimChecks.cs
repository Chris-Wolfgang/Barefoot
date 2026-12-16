using System.Diagnostics.CodeAnalysis;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Obe.Selectors;

namespace Wolfgang.Barefoot.Obe.Lookups;

/// <summary>
/// Checks what a claim asks for before any of it is typed into the booking site (Barefoot#85): the
/// codes have the form a selector accepts, the dates run forward, and there is at least one adult
/// and no negative count. A claim that fails is an error for that item, and the page is not touched.
/// </summary>
public static class ClaimChecks
{
    /// <summary>
    /// Checks a room lookup.
    /// </summary>
    /// <param name="lookup">The claimed lookup.</param>
    /// <param name="error">What is wrong, when something is.</param>
    /// <returns><see langword="true"/> when the lookup can be typed into the site.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="lookup"/> is <see langword="null"/>.</exception>
    public static bool TryCheck(ClaimedLookup lookup, [NotNullWhen(false)] out string? error)
    {
        ArgumentNullException.ThrowIfNull(lookup);

        error = FirstError
        (
            ObeSelectors.IsResortCode(lookup.ResortCode) ? null : "The resort code is not capital letters and digits.",
            lookup.CheckOut > lookup.CheckIn ? null : "The check-out is not after the check-in.",
            GuestsError(lookup.AdultCount, lookup.ChildCount, lookup.InfantCount)
        );

        return error is null;
    }



    /// <summary>
    /// Checks a flight set.
    /// </summary>
    /// <param name="flightSet">The claimed flight set.</param>
    /// <param name="error">What is wrong, when something is.</param>
    /// <returns><see langword="true"/> when the flight set can be typed into the site.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="flightSet"/> is <see langword="null"/>.</exception>
    public static bool TryCheck(ClaimedFlightSet flightSet, [NotNullWhen(false)] out string? error)
    {
        ArgumentNullException.ThrowIfNull(flightSet);

        error = FirstError
        (
            ObeSelectors.IsResortCode(flightSet.ResortCode) ? null : "The resort code is not capital letters and digits.",
            ObeSelectors.IsAirportCode(flightSet.DepartureAirportCode) ? null : "The departure airport code is not three capital letters.",
            ObeSelectors.IsAirportCode(flightSet.GatewayAirportCode) ? null : "The gateway airport code is not three capital letters.",
            flightSet.ReturnDate > flightSet.DepartDate ? null : "The return date is not after the departure date.",
            GuestsError(flightSet.AdultCount, flightSet.ChildCount, flightSet.InfantCount)
        );

        return error is null;
    }



    private static string? GuestsError(int adults, int children, int infants)
    {
        if (adults < 1)
        {
            return "There is no adult.";
        }

        return children < 0 || infants < 0 ? "A count of guests is negative." : null;
    }



    private static string? FirstError(params ReadOnlySpan<string?> errors)
    {
        foreach (var error in errors)
        {
            if (error is not null)
            {
                return error;
            }
        }

        return null;
    }
}
