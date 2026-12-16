using Wolfgang.Barefoot.Obe.Selectors;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Selectors;

/// <summary>
/// Selectors that hold a value are built only from a checked value (Barefoot#85).
/// </summary>
public sealed class ObeSelectorsTests
{
    [Fact]
    public void CalendarCell_when_given_a_day_names_its_cell()
    {
        Assert.Equal
        (
            "div[role=button][data-testid='calendar-cell-ui'][data-date='2026-08-09']",
            ObeSelectors.CalendarCell(new DateOnly(2026, 8, 9))
        );
    }



    [Fact]
    public void AirportOption_when_given_a_code_names_its_suggestion()
    {
        Assert.Equal("[role=option][data-key='PHL']", ObeSelectors.AirportOption("PHL"));
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("phl")]
    [InlineData("PH")]
    [InlineData("PHLX")]
    [InlineData("PHL'] , [x='")]
    [InlineData("PH1")]
    public void AirportOption_when_the_code_is_not_three_capital_letters_throws(string? code)
    {
        var thrown = Assert.Throws<ArgumentException>("airportCode", () => ObeSelectors.AirportOption(code!));

        Assert.StartsWith("An airport code is three capital letters.", thrown.Message, StringComparison.Ordinal);
    }



    [Theory]
    [InlineData("SLU")]
    [InlineData("BRP")]
    [InlineData("S")]
    [InlineData("SN1")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZ012345")]
    public void ResortOptionValue_when_given_a_code_returns_it(string code)
    {
        Assert.Equal(code, ObeSelectors.ResortOptionValue(code));
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456")]
    [InlineData("slu")]
    [InlineData("SL-U")]
    [InlineData("SLU ")]
    [InlineData("SLU'")]
    public void ResortOptionValue_when_the_code_is_not_capital_letters_and_digits_throws(string? code)
    {
        var thrown = Assert.Throws<ArgumentException>("resortCode", () => ObeSelectors.ResortOptionValue(code!));

        Assert.StartsWith
        (
            "A resort code is 1 to 32 capital letters and digits.",
            thrown.Message,
            StringComparison.Ordinal
        );
    }



    [Fact]
    public void Constants_when_read_are_the_selectors_the_notes_name()
    {
        Assert.Equal("select[name='rstCode']", ObeSelectors.ResortSelect);
        Assert.Equal("[data-testid^='card-itinerary-']", ObeSelectors.ItineraryCards);
        Assert.Equal("[data-testid='room-flight-price']", ObeSelectors.ItineraryPrice);
        Assert.Equal("[data-testid='flight-number-ui']", ObeSelectors.LegFlightNumber);
    }
}
