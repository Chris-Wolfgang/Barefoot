using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Validation;
using Wolfgang.Extensions.IComparable;

namespace Wolfgang.Barefoot.Core.Searches;

/// <summary>
/// The rules a search definition must meet (DESIGN §4). The editor and the API both call this one
/// validator, so a value the editor accepts is a value the API accepts.
/// </summary>
/// <remarks>
/// Every broken rule is reported, each with the field it is about and a typed code from
/// <see cref="SearchErrors"/>. The rules that need the database — the name is unique per owner, the
/// resorts and airports exist, the recipients are the owner's, the owner's active-search limit — are not here; they arrive with the
/// layer that can check them.
/// </remarks>
public static class SearchValidator
{
    /// <summary>The most characters of a name: the length of the column.</summary>
    public const int MaxNameLength = 200;



    /// <summary>
    /// The most nights a stay may have. It keeps a check-out date a date and a run a size someone
    /// would plan.
    /// </summary>
    public const int MaxNightCount = 60;



    /// <summary>The most adults, children or infants a search may name, each counted by itself.</summary>
    public const int MaxTravellerCount = 20;



    /// <summary>
    /// The most days a one-time window may cover, first and last day included: a year. A recurring
    /// window is a part of one year by what it is.
    /// </summary>
    public const int MaxWindowDays = 366;



    /// <summary>
    /// The most years after today a check-in date may be: a one-time window's last check-in is at
    /// most this many calendar years ahead (owner's decision, 2026-12-26; Barefoot#896). A recurring
    /// window names no year, so it always falls within the next one.
    /// </summary>
    public const int MaxYearsAhead = 2;



    /// <summary>The lowest run order: the search runs last.</summary>
    public const int LowestRunOrder = 1;



    /// <summary>The run order a new search starts with.</summary>
    public const int NormalRunOrder = SearchDefinition.NormalRunOrder;



    /// <summary>The highest run order: the search runs first.</summary>
    public const int HighestRunOrder = 99;



    /// <summary>
    /// Checks a definition against every rule.
    /// </summary>
    /// <param name="definition">What was entered.</param>
    /// <param name="today">
    /// Today's date, as the caller's clock gives it in UTC: no check-in date may be more than
    /// <see cref="MaxYearsAhead"/> years after it.
    /// </param>
    /// <returns>One failure per broken rule and field, in the order the fields are declared; empty when valid.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="definition"/> is <see langword="null"/>.</exception>
    public static IReadOnlyList<ValidationFailure> Validate(SearchDefinition definition, DateOnly today)
    {
        return Collect(definition, today);
    }



    /// <summary>
    /// Checks a definition against every rule that does not depend on the day: all but
    /// <see cref="MaxYearsAhead"/>. For a caller that looks only for what is left out, which no
    /// date changes.
    /// </summary>
    /// <param name="definition">What was entered.</param>
    /// <exception cref="ArgumentNullException"><paramref name="definition"/> is <see langword="null"/>.</exception>
    internal static IReadOnlyList<ValidationFailure> ValidateUndated(SearchDefinition definition)
    {
        return Collect(definition, today: null);
    }



    private static List<ValidationFailure> Collect(SearchDefinition definition, DateOnly? today)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var failures = new List<ValidationFailure>();

        CheckWhatToSearch(definition, failures);
        CheckWindow(definition, today, failures);
        CheckFlights(definition, failures);
        CheckFilters(definition, failures);
        CheckRecipients(definition, failures);

        return failures;
    }



    /// <summary>
    /// The check-in window a valid definition describes.
    /// </summary>
    /// <param name="definition">A definition <see cref="Validate"/> reports no failure for. How far ahead its dates are is not checked here.</param>
    /// <exception cref="ArgumentNullException"><paramref name="definition"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The definition's window fields are not valid.</exception>
    public static CheckInWindow BuildWindow(SearchDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var failures = new List<ValidationFailure>();
        CheckWindow(definition, today: null, failures);

        if (failures.Count > 0)
        {
            throw new ArgumentException($"The definition's check-in window is not valid: {failures[0].Message}", nameof(definition));
        }

        return definition.WindowKind == WindowKind.Recurring
            ? new RecurringWindow
            (
                new MonthDay(definition.RecurringFirstMonth!.Value, definition.RecurringFirstDay!.Value),
                new MonthDay(definition.RecurringLastMonth!.Value, definition.RecurringLastDay!.Value)
            )
            : new OneTimeWindow(definition.FirstCheckIn!.Value, definition.LastCheckIn!.Value);
    }



    private static void CheckWhatToSearch(SearchDefinition definition, List<ValidationFailure> failures)
    {
        if (string.IsNullOrWhiteSpace(definition.Name))
        {
            failures.Add(ValidationFailure.Of(SearchErrors.NameRequired, nameof(definition.Name)));
        }
        else if (definition.Name.Trim().Length > MaxNameLength)
        {
            failures.Add(ValidationFailure.Of(SearchErrors.NameTooLong, nameof(definition.Name), MaxNameLength));
        }

        if (definition.Brand == Brand.NotSet || !Enum.IsDefined(definition.Brand))
        {
            failures.Add(ValidationFailure.Of(SearchErrors.BrandUnknown, nameof(definition.Brand), (int)definition.Brand));
        }

        if (definition.ResortIds.Count == 0)
        {
            failures.Add(ValidationFailure.Of(SearchErrors.ResortsRequired, nameof(definition.ResortIds)));
        }

        if (definition.NightCount < 1)
        {
            failures.Add(ValidationFailure.Of(SearchErrors.NightsNotPositive, nameof(definition.NightCount), definition.NightCount));
        }

        else if (definition.NightCount > MaxNightCount)
        {
            failures.Add(ValidationFailure.Of(SearchErrors.NightsTooMany, nameof(definition.NightCount), MaxNightCount, definition.NightCount));
        }

        if (definition.AdultCount < 1)
        {
            failures.Add(ValidationFailure.Of(SearchErrors.AdultsNotPositive, nameof(definition.AdultCount), definition.AdultCount));
        }
        else if (definition.AdultCount > MaxTravellerCount)
        {
            failures.Add(ValidationFailure.Of(SearchErrors.TravellersTooMany, nameof(definition.AdultCount), MaxTravellerCount, definition.AdultCount));
        }

        CheckYoungTravellers(definition.ChildCount, nameof(definition.ChildCount), definition.Brand, failures);
        CheckYoungTravellers(definition.InfantCount, nameof(definition.InfantCount), definition.Brand, failures);

        if (!definition.RunOrder.IsInRange(LowestRunOrder, HighestRunOrder))
        {
            failures.Add
            (
                ValidationFailure.Of
                (
                    SearchErrors.RunOrderOutOfRange,
                    nameof(definition.RunOrder),
                    definition.RunOrder,
                    LowestRunOrder,
                    HighestRunOrder
                )
            );
        }
    }



    private static void CheckYoungTravellers
    (
        int count,
        string field,
        Brand brand,
        List<ValidationFailure> failures
    )
    {
        if (count < 0)
        {
            failures.Add(ValidationFailure.Of(SearchErrors.TravellersNegative, field, count));
        }
        else if (count > 0 && brand == Brand.Sandals)
        {
            failures.Add(ValidationFailure.Of(SearchErrors.ChildrenNeedBeaches, field, brand));
        }
        else if (count > MaxTravellerCount)
        {
            failures.Add(ValidationFailure.Of(SearchErrors.TravellersTooMany, field, MaxTravellerCount, count));
        }
    }



    private static void CheckWindow(SearchDefinition definition, DateOnly? today, List<ValidationFailure> failures)
    {
        switch (definition.WindowKind)
        {
            case WindowKind.Recurring:
                CheckRecurringWindow(definition, failures);
                break;

            case WindowKind.OneTime:
                CheckOneTimeWindow(definition, today, failures);
                break;

            default:
                failures.Add(ValidationFailure.Of(SearchErrors.WindowKindUnknown, nameof(definition.WindowKind), (int)definition.WindowKind));
                break;
        }
    }



    private static void CheckRecurringWindow(SearchDefinition definition, List<ValidationFailure> failures)
    {
        CheckMonthDay
        (
            definition.RecurringFirstMonth,
            nameof(definition.RecurringFirstMonth),
            definition.RecurringFirstDay,
            nameof(definition.RecurringFirstDay),
            failures
        );
        CheckMonthDay
        (
            definition.RecurringLastMonth,
            nameof(definition.RecurringLastMonth),
            definition.RecurringLastDay,
            nameof(definition.RecurringLastDay),
            failures
        );

        RefuseOtherKind(definition.FirstCheckIn.HasValue, nameof(definition.FirstCheckIn), failures);
        RefuseOtherKind(definition.LastCheckIn.HasValue, nameof(definition.LastCheckIn), failures);
    }



    private static void CheckMonthDay
    (
        int? month,
        string monthField,
        int? day,
        string dayField,
        List<ValidationFailure> failures
    )
    {
        if (month is null)
        {
            failures.Add(ValidationFailure.Of(SearchErrors.WindowIncomplete, monthField));
        }

        if (day is null)
        {
            failures.Add(ValidationFailure.Of(SearchErrors.WindowIncomplete, dayField));
        }

        if (month is { } m && day is { } d && !IsDayOfYear(m, d))
        {
            failures.Add(ValidationFailure.Of(SearchErrors.WindowDayInvalid, m.IsInRange(1, 12) ? dayField : monthField, m, d));
        }
    }



    private static bool IsDayOfYear(int month, int day)
    {
        // 2024 is a leap year: 29 February is a day a recurring window may name.
        return month.IsInRange(1, 12) && day.IsInRange(1, DateTime.DaysInMonth(2024, month));
    }



    // today is for how far ahead the dates may go; null leaves that rule out.
    private static void CheckOneTimeWindow(SearchDefinition definition, DateOnly? today, List<ValidationFailure> failures)
    {
        if (definition.FirstCheckIn is null)
        {
            failures.Add(ValidationFailure.Of(SearchErrors.WindowIncomplete, nameof(definition.FirstCheckIn)));
        }

        if (definition.LastCheckIn is null)
        {
            failures.Add(ValidationFailure.Of(SearchErrors.WindowIncomplete, nameof(definition.LastCheckIn)));
        }

        if (definition.FirstCheckIn is { } first && definition.LastCheckIn is { } last)
        {
            var days = last.DayNumber - first.DayNumber + 1;

            if (last < first)
            {
                failures.Add(ValidationFailure.Of(SearchErrors.WindowDatesReversed, nameof(definition.LastCheckIn), first, last));
            }
            else if (days > MaxWindowDays)
            {
                failures.Add(ValidationFailure.Of(SearchErrors.WindowTooLong, nameof(definition.LastCheckIn), MaxWindowDays, days));
            }
            else if (today is { } day && last > day.AddYears(MaxYearsAhead))
            {
                failures.Add
                (
                    ValidationFailure.Of
                    (
                        SearchErrors.WindowTooFarAhead,
                        nameof(definition.LastCheckIn),
                        last,
                        MaxYearsAhead,
                        day.AddYears(MaxYearsAhead)
                    )
                );
            }
        }

        RefuseOtherKind(definition.RecurringFirstMonth.HasValue, nameof(definition.RecurringFirstMonth), failures);
        RefuseOtherKind(definition.RecurringFirstDay.HasValue, nameof(definition.RecurringFirstDay), failures);
        RefuseOtherKind(definition.RecurringLastMonth.HasValue, nameof(definition.RecurringLastMonth), failures);
        RefuseOtherKind(definition.RecurringLastDay.HasValue, nameof(definition.RecurringLastDay), failures);
    }



    private static void RefuseOtherKind(bool isSet, string field, List<ValidationFailure> failures)
    {
        if (isSet)
        {
            failures.Add(ValidationFailure.Of(SearchErrors.WindowModeMixed, field));
        }
    }



    private static void CheckFlights(SearchDefinition definition, List<ValidationFailure> failures)
    {
        if (definition.Cabin is { } cabin && !Enum.IsDefined(cabin))
        {
            failures.Add(ValidationFailure.Of(SearchErrors.CabinUnknown, nameof(definition.Cabin), (int)cabin));
        }

        if (definition.IncludeFlights)
        {
            if (definition.Cabin is null)
            {
                failures.Add(ValidationFailure.Of(SearchErrors.CabinRequired, nameof(definition.Cabin)));
            }

            if (definition.DepartureAirportIds.Count == 0)
            {
                failures.Add(ValidationFailure.Of(SearchErrors.AirportsRequired, nameof(definition.DepartureAirportIds)));
            }

            return;
        }

        RefuseWithoutFlights(definition.Cabin.HasValue, nameof(definition.Cabin), failures);
        RefuseWithoutFlights(definition.DepartureAirportIds.Count > 0, nameof(definition.DepartureAirportIds), failures);
        RefuseWithoutFlights(definition.MaxFlightMinutes.HasValue, nameof(definition.MaxFlightMinutes), failures);
        RefuseWithoutFlights(definition.MaxStopCount.HasValue, nameof(definition.MaxStopCount), failures);
    }



    private static void RefuseWithoutFlights(bool isSet, string field, List<ValidationFailure> failures)
    {
        if (isSet)
        {
            failures.Add(ValidationFailure.Of(SearchErrors.FlightFieldWithoutFlights, field));
        }
    }



    private static void CheckFilters(SearchDefinition definition, List<ValidationFailure> failures)
    {
        if (definition.MaxTotalAmount is <= 0)
        {
            failures.Add(ValidationFailure.Of(SearchErrors.LimitNotPositive, nameof(definition.MaxTotalAmount), definition.MaxTotalAmount));
        }

        if (definition.MaxDriveMinutes is <= 0)
        {
            failures.Add(ValidationFailure.Of(SearchErrors.LimitNotPositive, nameof(definition.MaxDriveMinutes), definition.MaxDriveMinutes));
        }

        if (definition.MaxFlightMinutes is <= 0)
        {
            failures.Add(ValidationFailure.Of(SearchErrors.LimitNotPositive, nameof(definition.MaxFlightMinutes), definition.MaxFlightMinutes));
        }

        if (definition.MaxStopCount is < 0)
        {
            failures.Add(ValidationFailure.Of(SearchErrors.MaxStopsNegative, nameof(definition.MaxStopCount), definition.MaxStopCount));
        }

        RefuseRepeats(definition.RoomLevelIds, SearchErrors.FilterValueRepeated, nameof(definition.RoomLevelIds), failures);
        RefuseRepeats(definition.RoomViewIds, SearchErrors.FilterValueRepeated, nameof(definition.RoomViewIds), failures);
        RefuseRepeats(definition.RoomTypeIds, SearchErrors.FilterValueRepeated, nameof(definition.RoomTypeIds), failures);
        RefuseRepeats(definition.MustHaveFeatureIds, SearchErrors.FilterValueRepeated, nameof(definition.MustHaveFeatureIds), failures);
    }


    private static void CheckRecipients(SearchDefinition definition, List<ValidationFailure> failures)
    {
        RefuseRepeats(definition.RecipientIds, SearchErrors.RecipientRepeated, nameof(definition.RecipientIds), failures);
    }



    /// <summary>Reports each id that is in the list more than once, once however often it repeats.</summary>
    private static void RefuseRepeats
    (
        IReadOnlyList<Guid> ids,
        ErrorCode code,
        string field,
        List<ValidationFailure> failures
    )
    {
        failures.AddRange
        (
            ids
                .GroupBy(id => id)
                .Where(group => group.Skip(1).Any())
                .Select(group => ValidationFailure.Of(code, field, group.Key))
        );
    }
}
