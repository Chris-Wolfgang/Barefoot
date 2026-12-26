using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Validation;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Searches;

public sealed class SearchValidatorTests
{
    private static readonly DateOnly Today = new(2026, 1, 14);

    private static readonly Guid Resort = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid Airport = Guid.Parse("22222222-2222-2222-2222-222222222222");



    [Fact]
    public void Validate_when_a_recurring_search_without_flights_is_complete_reports_nothing()
    {
        Assert.Empty(SearchValidator.Validate(Recurring(), Today));
    }



    [Fact]
    public void Validate_when_a_one_time_Beaches_search_with_flights_and_every_filter_is_complete_reports_nothing()
    {
        var definition = OneTime() with
        {
            Brand = Brand.Beaches,
            ChildCount = 2,
            InfantCount = 1,
            IncludeFlights = true,
            Cabin = Cabin.PremiumEconomy,
            DepartureAirportIds = [Airport],
            MaxTotalAmount = 0.01m,
            MaxDriveMinutes = 1,
            MaxFlightMinutes = 1,
            MaxStopCount = 0,
            RunOrder = 99,
        };

        Assert.Empty(SearchValidator.Validate(definition, Today));
    }



    [Fact]
    public void Validate_when_the_definition_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>(() => SearchValidator.Validate(null!, Today));
    }



    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void Validate_when_the_name_is_empty_reports_name_required(string name)
    {
        AssertOnly(Recurring() with { Name = name }, SearchErrors.NameRequired, "Name", "Give the search a name.");
    }



    [Fact]
    public void Validate_when_the_name_is_longer_than_is_stored_reports_name_too_long()
    {
        var tooLong = new string('a', SearchValidator.MaxNameLength + 1);

        AssertOnly(Recurring() with { Name = tooLong }, SearchErrors.NameTooLong, "Name", "A search name is at most 200 characters.");
    }



    [Fact]
    public void Validate_when_the_name_is_as_long_as_is_stored_accepts_it_whatever_the_space_around_it()
    {
        var longest = new string('a', SearchValidator.MaxNameLength);

        Assert.Equal(200, longest.Length);
        Assert.Empty(SearchValidator.Validate(Recurring() with { Name = "  " + longest + " " }, Today));
    }



    [Fact]
    public void Validate_when_the_brand_is_not_defined_reports_brand_unknown()
    {
        AssertOnly(Recurring() with { Brand = (Brand)7 }, SearchErrors.BrandUnknown, "Brand", "'7' is not a brand.");
    }



    [Fact]
    public void Validate_when_the_brand_is_not_set_reports_brand_unknown()
    {
        AssertOnly(Recurring() with { Brand = Brand.NotSet }, SearchErrors.BrandUnknown, "Brand", "'0' is not a brand.");
    }



    [Fact]
    public void Validate_when_no_resort_is_chosen_reports_resorts_required()
    {
        AssertOnly(Recurring() with { ResortIds = [] }, SearchErrors.ResortsRequired, "ResortIds", "Choose at least one resort.");
    }



    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Validate_when_nights_is_not_positive_reports_it_with_the_value(int nights)
    {
        AssertOnly
        (
            Recurring() with { NightCount = nights },
            SearchErrors.NightsNotPositive,
            "NightCount",
            string.Create(System.Globalization.CultureInfo.InvariantCulture, $"A stay is at least 1 night; {nights} was given.")
        );
    }



    [Theory]
    [InlineData(61)]
    [InlineData(int.MaxValue)]
    public void Validate_when_nights_is_above_the_most_reports_it_with_the_most_and_the_value(int nights)
    {
        AssertOnly
        (
            Recurring() with { NightCount = nights },
            SearchErrors.NightsTooMany,
            "NightCount",
            string.Create(System.Globalization.CultureInfo.InvariantCulture, $"A stay is at most 60 nights; {nights} was given.")
        );
    }



    [Fact]
    public void Validate_when_nights_and_travellers_are_the_most_reports_nothing()
    {
        var most = Recurring() with
        {
            Brand = Brand.Beaches,
            NightCount = SearchValidator.MaxNightCount,
            AdultCount = SearchValidator.MaxTravellerCount,
            ChildCount = SearchValidator.MaxTravellerCount,
            InfantCount = SearchValidator.MaxTravellerCount,
        };

        Assert.Empty(SearchValidator.Validate(most, Today));
    }



    [Fact]
    public void Validate_when_a_number_of_travellers_is_above_the_most_reports_each_field()
    {
        var failures = SearchValidator.Validate(Recurring() with { Brand = Brand.Beaches, AdultCount = 21, ChildCount = 22, InfantCount = int.MaxValue }, Today);

        Assert.Equal
        (
            [
                (SearchErrors.TravellersTooMany, "AdultCount", "A number of travellers is at most 20; 21 was given."),
                (SearchErrors.TravellersTooMany, "ChildCount", "A number of travellers is at most 20; 22 was given."),
                (SearchErrors.TravellersTooMany, "InfantCount", "A number of travellers is at most 20; 2147483647 was given."),
            ],
            failures.Select(Shape)
        );
    }



    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void Validate_when_adults_is_not_positive_reports_it_with_the_value(int adults)
    {
        AssertOnly
        (
            Recurring() with { AdultCount = adults },
            SearchErrors.AdultsNotPositive,
            "AdultCount",
            string.Create(System.Globalization.CultureInfo.InvariantCulture, $"A search needs at least 1 adult; {adults} was given.")
        );
    }



    [Fact]
    public void Validate_when_children_or_infants_are_negative_reports_each_field()
    {
        var failures = SearchValidator.Validate(Recurring() with { Brand = Brand.Beaches, ChildCount = -1, InfantCount = -3 }, Today);

        Assert.Equal
        (
            [
                (SearchErrors.TravellersNegative, "ChildCount", "A number of travellers cannot be below 0; -1 was given."),
                (SearchErrors.TravellersNegative, "InfantCount", "A number of travellers cannot be below 0; -3 was given."),
            ],
            failures.Select(Shape)
        );
    }



    [Fact]
    public void Validate_when_a_Sandals_search_has_children_or_infants_reports_each_field()
    {
        var failures = SearchValidator.Validate(Recurring() with { ChildCount = 1, InfantCount = 2 }, Today);

        const string Message = "Sandals resorts are adults-only. Children and infants can travel only on a Beaches search.";
        Assert.Equal
        (
            [
                (SearchErrors.ChildrenNeedBeaches, "ChildCount", Message),
                (SearchErrors.ChildrenNeedBeaches, "InfantCount", Message),
            ],
            failures.Select(Shape)
        );
    }



    [Fact]
    public void Validate_when_a_Beaches_search_has_children_and_infants_reports_nothing()
    {
        Assert.Empty(SearchValidator.Validate(Recurring() with { Brand = Brand.Beaches, ChildCount = 3, InfantCount = 1 }, Today));
    }



    [Theory]
    [InlineData(1, true)]
    [InlineData(50, true)]
    [InlineData(99, true)]
    [InlineData(0, false)]
    [InlineData(100, false)]
    [InlineData(-5, false)]
    public void Validate_when_the_run_order_is_given_accepts_1_to_99_only(int runOrder, bool valid)
    {
        var failures = SearchValidator.Validate(Recurring() with { RunOrder = runOrder }, Today);

        if (valid)
        {
            Assert.Empty(failures);
        }
        else
        {
            var failure = Assert.Single(failures);
            Assert.Same(SearchErrors.RunOrderOutOfRange, failure.Code);
            Assert.Equal("RunOrder", failure.Field);
            Assert.Equal(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"The run order is between 1 and 99; {runOrder} was given."), failure.Message);
        }
    }



    [Fact]
    public void Validate_when_no_run_order_is_given_uses_normal()
    {
        Assert.Equal(50, Recurring().RunOrder);
        Assert.Equal(1, SearchValidator.LowestRunOrder);
        Assert.Equal(50, SearchValidator.NormalRunOrder);
        Assert.Equal(99, SearchValidator.HighestRunOrder);
    }



    [Fact]
    public void Validate_when_the_window_kind_is_not_defined_reports_window_kind_unknown()
    {
        AssertOnly
        (
            Recurring() with { WindowKind = (WindowKind)5 },
            SearchErrors.WindowKindUnknown,
            "WindowKind",
            "'5' is not a kind of check-in window."
        );
    }



    [Fact]
    public void Validate_when_the_window_kind_is_not_set_reports_window_kind_unknown()
    {
        AssertOnly
        (
            Recurring() with { WindowKind = WindowKind.NotSet },
            SearchErrors.WindowKindUnknown,
            "WindowKind",
            "'0' is not a kind of check-in window."
        );
    }



    [Fact]
    public void Validate_when_a_recurring_window_has_no_values_reports_each_missing_field()
    {
        var definition = Recurring() with
        {
            RecurringFirstMonth = null,
            RecurringFirstDay = null,
            RecurringLastMonth = null,
            RecurringLastDay = null,
        };

        Assert.Equal
        (
            ["RecurringFirstMonth", "RecurringFirstDay", "RecurringLastMonth", "RecurringLastDay"],
            SearchValidator.Validate(definition, Today).Select(failure => failure.Field)
        );
        Assert.All(SearchValidator.Validate(definition, Today), failure => Assert.Same(SearchErrors.WindowIncomplete, failure.Code));
    }



    [Fact]
    public void Validate_when_a_recurring_window_has_a_month_but_no_day_reports_only_the_day()
    {
        AssertOnly
        (
            Recurring() with { RecurringLastDay = null },
            SearchErrors.WindowIncomplete,
            "RecurringLastDay",
            "The check-in window is missing a value."
        );
    }



    [Theory]
    [InlineData(2, 30, "RecurringFirstDay", "There is no day 30 in month 2.")]
    [InlineData(4, 31, "RecurringFirstDay", "There is no day 31 in month 4.")]
    [InlineData(6, 0, "RecurringFirstDay", "There is no day 0 in month 6.")]
    [InlineData(13, 1, "RecurringFirstMonth", "There is no day 1 in month 13.")]
    [InlineData(0, 1, "RecurringFirstMonth", "There is no day 1 in month 0.")]
    public void Validate_when_a_recurring_window_starts_on_a_day_that_does_not_exist_reports_the_field_at_fault
    (
        int month,
        int day,
        string field,
        string message
    )
    {
        AssertOnly
        (
            Recurring() with { RecurringFirstMonth = month, RecurringFirstDay = day },
            SearchErrors.WindowDayInvalid,
            field,
            message
        );
    }



    [Fact]
    public void Validate_when_a_recurring_window_ends_on_a_day_that_does_not_exist_reports_the_last_day()
    {
        AssertOnly
        (
            Recurring() with { RecurringLastMonth = 11, RecurringLastDay = 31 },
            SearchErrors.WindowDayInvalid,
            "RecurringLastDay",
            "There is no day 31 in month 11."
        );
    }



    [Theory]
    [InlineData(2, 29)]
    [InlineData(1, 1)]
    [InlineData(12, 31)]
    public void Validate_when_a_recurring_window_names_an_edge_day_of_the_year_accepts_it(int month, int day)
    {
        Assert.Empty(SearchValidator.Validate(Recurring() with { RecurringFirstMonth = month, RecurringFirstDay = day }, Today));
    }



    [Fact]
    public void Validate_when_a_recurring_window_wraps_the_year_accepts_it()
    {
        var definition = Recurring() with
        {
            RecurringFirstMonth = 12,
            RecurringFirstDay = 20,
            RecurringLastMonth = 1,
            RecurringLastDay = 5,
        };

        Assert.Empty(SearchValidator.Validate(definition, Today));
    }



    [Fact]
    public void Validate_when_a_recurring_window_also_has_one_time_dates_reports_window_mode_mixed_for_each()
    {
        var definition = Recurring() with
        {
            FirstCheckIn = new DateOnly(2027, 6, 1),
            LastCheckIn = new DateOnly(2027, 6, 14),
        };

        const string Message = "A check-in window is either recurring or one-time. This value belongs to the other kind.";
        Assert.Equal
        (
            [
                (SearchErrors.WindowModeMixed, "FirstCheckIn", Message),
                (SearchErrors.WindowModeMixed, "LastCheckIn", Message),
            ],
            SearchValidator.Validate(definition, Today).Select(Shape)
        );
    }



    [Fact]
    public void Validate_when_a_one_time_window_has_no_dates_reports_each_missing_field()
    {
        var failures = SearchValidator.Validate(OneTime() with { FirstCheckIn = null, LastCheckIn = null }, Today);

        Assert.Equal(["FirstCheckIn", "LastCheckIn"], failures.Select(failure => failure.Field));
        Assert.All(failures, failure => Assert.Same(SearchErrors.WindowIncomplete, failure.Code));
    }



    [Fact]
    public void Validate_when_a_one_time_window_covers_more_than_a_year_reports_the_most_and_its_days()
    {
        AssertOnly
        (
            OneTime() with { FirstCheckIn = new DateOnly(2027, 1, 1), LastCheckIn = new DateOnly(2028, 1, 2) },
            SearchErrors.WindowTooLong,
            "LastCheckIn",
            "A check-in window covers at most 366 days; this one covers 367."
        );
        AssertOnly
        (
            OneTime() with { FirstCheckIn = DateOnly.MinValue, LastCheckIn = DateOnly.MaxValue },
            SearchErrors.WindowTooLong,
            "LastCheckIn",
            "A check-in window covers at most 366 days; this one covers 3652059."
        );
    }



    [Fact]
    public void Validate_when_a_one_time_window_covers_exactly_the_most_days_reports_nothing()
    {
        Assert.Empty(SearchValidator.Validate(OneTime() with { FirstCheckIn = new DateOnly(2027, 1, 1), LastCheckIn = new DateOnly(2028, 1, 1) }, Today));
    }



    [Fact]
    public void Validate_when_a_one_time_window_ends_before_it_starts_reports_both_dates()
    {
        AssertOnly
        (
            OneTime() with { FirstCheckIn = new DateOnly(2027, 6, 14), LastCheckIn = new DateOnly(2027, 6, 13) },
            SearchErrors.WindowDatesReversed,
            "LastCheckIn",
            "The last check-in date, 2027-06-13, is before the first, 2027-06-14."
        );
    }



    [Fact]
    public void Validate_when_a_one_time_window_is_a_single_date_accepts_it()
    {
        var date = new DateOnly(2027, 6, 14);

        Assert.Empty(SearchValidator.Validate(OneTime() with { FirstCheckIn = date, LastCheckIn = date }, Today));
    }



    [Fact]
    public void Validate_when_a_one_time_window_also_has_recurring_values_reports_window_mode_mixed_for_each()
    {
        var definition = OneTime() with
        {
            RecurringFirstMonth = 3,
            RecurringFirstDay = 10,
            RecurringLastMonth = 3,
            RecurringLastDay = 20,
        };

        var failures = SearchValidator.Validate(definition, Today);

        Assert.Equal
        (
            ["RecurringFirstMonth", "RecurringFirstDay", "RecurringLastMonth", "RecurringLastDay"],
            failures.Select(failure => failure.Field)
        );
        Assert.All(failures, failure => Assert.Same(SearchErrors.WindowModeMixed, failure.Code));
    }



    [Fact]
    public void Validate_when_flights_are_on_without_a_cabin_or_an_airport_reports_both()
    {
        var failures = SearchValidator.Validate(Recurring() with { IncludeFlights = true }, Today);

        Assert.Equal
        (
            [
                (SearchErrors.CabinRequired, "Cabin", "Choose a cabin, or turn flights off."),
                (SearchErrors.AirportsRequired, "DepartureAirportIds", "Choose at least one departure airport, or turn flights off."),
            ],
            failures.Select(Shape)
        );
    }



    [Fact]
    public void Validate_when_flights_are_on_with_flight_filters_accepts_them()
    {
        var definition = Recurring() with
        {
            IncludeFlights = true,
            Cabin = Cabin.Economy,
            DepartureAirportIds = [Airport],
            MaxFlightMinutes = 600,
            MaxStopCount = 1,
        };

        Assert.Empty(SearchValidator.Validate(definition, Today));
    }



    [Fact]
    public void Validate_when_the_cabin_is_not_defined_reports_cabin_unknown()
    {
        var definition = Recurring() with
        {
            IncludeFlights = true,
            Cabin = (Cabin)9,
            DepartureAirportIds = [Airport],
        };

        AssertOnly(definition, SearchErrors.CabinUnknown, "Cabin", "'9' is not a cabin.");
    }



    [Fact]
    public void Validate_when_flights_are_off_reports_every_flight_only_value_that_is_set()
    {
        var definition = Recurring() with
        {
            Cabin = Cabin.Business,
            DepartureAirportIds = [Airport],
            MaxFlightMinutes = 600,
            MaxStopCount = 1,
        };

        var failures = SearchValidator.Validate(definition, Today);

        Assert.Equal(["Cabin", "DepartureAirportIds", "MaxFlightMinutes", "MaxStopCount"], failures.Select(failure => failure.Field));
        Assert.All
        (
            failures,
            failure =>
            {
                Assert.Same(SearchErrors.FlightFieldWithoutFlights, failure.Code);
                Assert.Equal("This applies to flights, and the search does not include flights.", failure.Message);
            }
        );
    }



    [Theory]
    [InlineData("MaxFlightMinutes")]
    [InlineData("MaxStopCount")]
    public void Validate_when_flights_are_off_and_one_flight_filter_is_set_reports_only_that_one(string field)
    {
        var definition = string.Equals(field, "MaxStopCount", StringComparison.Ordinal)
            ? Recurring() with { MaxStopCount = 0 }
            : Recurring() with { MaxFlightMinutes = 300 };

        AssertOnly
        (
            definition,
            SearchErrors.FlightFieldWithoutFlights,
            field,
            "This applies to flights, and the search does not include flights."
        );
    }



    [Fact]
    public void Validate_when_limits_are_zero_or_negative_reports_each()
    {
        var definition = Recurring() with
        {
            IncludeFlights = true,
            Cabin = Cabin.Economy,
            DepartureAirportIds = [Airport],
            MaxTotalAmount = 0m,
            MaxDriveMinutes = -5,
            MaxFlightMinutes = 0,
            MaxStopCount = -1,
        };

        Assert.Equal
        (
            [
                (SearchErrors.LimitNotPositive, "MaxTotalAmount", "This limit must be greater than 0; 0 was given."),
                (SearchErrors.LimitNotPositive, "MaxDriveMinutes", "This limit must be greater than 0; -5 was given."),
                (SearchErrors.LimitNotPositive, "MaxFlightMinutes", "This limit must be greater than 0; 0 was given."),
                (SearchErrors.MaxStopsNegative, "MaxStopCount", "The most stops cannot be below 0; -1 was given."),
            ],
            SearchValidator.Validate(definition, Today).Select(Shape)
        );
    }



    [Fact]
    public void Validate_when_a_price_limit_is_negative_reports_it_in_invariant_format()
    {
        AssertOnly
        (
            Recurring() with { MaxTotalAmount = -1234.5m },
            SearchErrors.LimitNotPositive,
            "MaxTotalAmount",
            "This limit must be greater than 0; -1234.5 was given."
        );
    }



    [Fact]
    public void Validate_when_several_rules_are_broken_reports_them_in_field_order()
    {
        var definition = Recurring() with
        {
            Name = " ",
            ResortIds = [],
            NightCount = 0,
            RecurringLastDay = null,
            MaxDriveMinutes = 0,
        };

        Assert.Equal
        (
            ["Name", "ResortIds", "NightCount", "RecurringLastDay", "MaxDriveMinutes"],
            SearchValidator.Validate(definition, Today).Select(failure => failure.Field)
        );
    }



    [Fact]
    public void Validate_when_a_recipient_is_chosen_twice_reports_it_once_and_leaves_the_others()
    {
        var twice = Guid.Parse("0a1b2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d");
        var once = Guid.Parse("5d0c6f0e-3a51-4c1d-8a43-1b2c3d4e5f60");
        var definition = Recurring() with { RecipientIds = [twice, once, twice, twice] };

        var failure = Assert.Single(SearchValidator.Validate(definition, Today));

        Assert.Same(SearchErrors.RecipientRepeated, failure.Code);
        Assert.Equal("RecipientIds", failure.Field);
        Assert.Equal("A recipient can be chosen once per search; 0a1b2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d is chosen more than once.", failure.Message);
    }



    [Theory]
    [InlineData("RoomLevelIds")]
    [InlineData("RoomViewIds")]
    [InlineData("RoomTypeIds")]
    [InlineData("MustHaveFeatureIds")]
    public void Validate_when_a_filter_value_is_chosen_more_than_once_reports_it_once_for_that_filter(string field)
    {
        var twice = Guid.Parse("0a1b2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d");
        var once = Guid.Parse("5d0c6f0e-3a51-4c1d-8a43-1b2c3d4e5f60");
        IReadOnlyList<Guid> chosen = [twice, once, twice, twice];
        var definition = field switch
        {
            "RoomLevelIds" => Recurring() with { RoomLevelIds = chosen },
            "RoomViewIds" => Recurring() with { RoomViewIds = chosen },
            "RoomTypeIds" => Recurring() with { RoomTypeIds = chosen },
            _ => Recurring() with { MustHaveFeatureIds = chosen },
        };

        var failure = Assert.Single(SearchValidator.Validate(definition, Today));

        Assert.Same(SearchErrors.FilterValueRepeated, failure.Code);
        Assert.Equal(field, failure.Field);
        Assert.Equal("A value can be chosen once per filter; 0a1b2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d is chosen more than once.", failure.Message);
    }



    [Fact]
    public void Validate_when_one_value_is_chosen_in_every_filter_reports_nothing()
    {
        var value = Guid.Parse("0a1b2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d");
        var definition = Recurring() with
        {
            RoomLevelIds = [value],
            RoomViewIds = [value],
            RoomTypeIds = [value],
            MustHaveFeatureIds = [value],
        };

        Assert.Empty(SearchValidator.Validate(definition, Today));
    }



    [Fact]
    public void Validate_when_the_stay_is_one_night_reports_nothing()
    {
        Assert.Empty(SearchValidator.Validate(Recurring() with { NightCount = 1 }, Today));
    }



    [Fact]
    public void Validate_when_one_adult_travels_alone_reports_nothing()
    {
        Assert.Empty(SearchValidator.Validate(Recurring() with { AdultCount = 1 }, Today));
    }



    [Fact]
    public void Validate_when_each_recipient_is_chosen_once_reports_nothing()
    {
        var definition = Recurring() with
        {
            RecipientIds = [Guid.Parse("0a1b2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d"), Guid.Parse("5d0c6f0e-3a51-4c1d-8a43-1b2c3d4e5f60")],
        };

        Assert.Empty(SearchValidator.Validate(definition, Today));
    }



    [Fact]
    public void Validate_when_every_error_code_is_read_finds_them_all_422_warnings_with_unique_names()
    {
        var codes = typeof(SearchErrors)
            .GetFields()
            .Select(field => (ErrorCode)field.GetValue(null)!)
            .ToList();

        Assert.Equal(26, codes.Count);
        Assert.Equal(codes.Count, codes.Select(code => code.Name).Distinct(StringComparer.Ordinal).Count());
        Assert.All
        (
            codes,
            code =>
            {
                Assert.Equal(422, code.Status);
                Assert.Equal(ErrorSeverity.Warning, code.Severity);
                Assert.StartsWith("search.", code.Name, StringComparison.Ordinal);
            }
        );
    }



    [Fact]
    public void BuildWindow_when_the_definition_is_recurring_returns_a_recurring_window()
    {
        var window = SearchValidator.BuildWindow(Recurring());

        Assert.Equal(new RecurringWindow(new MonthDay(3, 10), new MonthDay(3, 20)), window);
    }



    [Fact]
    public void BuildWindow_when_the_definition_is_one_time_returns_a_one_time_window()
    {
        var window = Assert.IsType<OneTimeWindow>(SearchValidator.BuildWindow(OneTime()));

        Assert.Equal(new DateOnly(2027, 6, 1), window.First);
        Assert.Equal(new DateOnly(2027, 6, 14), window.Last);
    }



    [Fact]
    public void BuildWindow_when_the_window_is_not_valid_throws_with_the_first_reason()
    {
        var exception = Assert.Throws<ArgumentException>
        (
            () => SearchValidator.BuildWindow(Recurring() with { RecurringFirstMonth = 13 })
        );

        Assert.Equal("definition", exception.ParamName);
        Assert.Contains("There is no day 10 in month 13.", exception.Message, StringComparison.Ordinal);
    }



    [Fact]
    public void BuildWindow_when_only_other_fields_are_invalid_still_builds_the_window()
    {
        var window = SearchValidator.BuildWindow(Recurring() with { Name = string.Empty, NightCount = 0 });

        Assert.IsType<RecurringWindow>(window);
    }



    [Fact]
    public void BuildWindow_when_the_definition_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>(() => SearchValidator.BuildWindow(null!));
    }



    [Fact]
    public void Of_when_given_a_code_and_values_fills_the_message()
    {
        var failure = ValidationFailure.Of(SearchErrors.NightsNotPositive, "NightCount", 0);

        Assert.Same(SearchErrors.NightsNotPositive, failure.Code);
        Assert.Equal("NightCount", failure.Field);
        Assert.Equal("A stay is at least 1 night; 0 was given.", failure.Message);
    }



    [Fact]
    public void Of_when_the_code_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>(() => ValidationFailure.Of(null!, "NightCount"));
    }



    private static SearchDefinition Recurring()
    {
        return new SearchDefinition
        {
            Name = "Spring in Jamaica",
            Brand = Brand.Sandals,
            ResortIds = [Resort],
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.Recurring,
            RecurringFirstMonth = 3,
            RecurringFirstDay = 10,
            RecurringLastMonth = 3,
            RecurringLastDay = 20,
        };
    }



    private static SearchDefinition OneTime()
    {
        return new SearchDefinition
        {
            Name = "Anniversary",
            Brand = Brand.Sandals,
            ResortIds = [Resort],
            NightCount = 5,
            AdultCount = 2,
            WindowKind = WindowKind.OneTime,
            FirstCheckIn = new DateOnly(2027, 6, 1),
            LastCheckIn = new DateOnly(2027, 6, 14),
        };
    }



    private static (ErrorCode Code, string Field, string Message) Shape(ValidationFailure failure)
    {
        return (failure.Code, failure.Field, failure.Message);
    }



    private static void AssertOnly
    (
        SearchDefinition definition,
        ErrorCode code,
        string field,
        string message
    )
    {
        var failure = Assert.Single(SearchValidator.Validate(definition, Today));

        Assert.Same(code, failure.Code);
        Assert.Equal(field, failure.Field);
        Assert.Equal(message, failure.Message);
    }
}
