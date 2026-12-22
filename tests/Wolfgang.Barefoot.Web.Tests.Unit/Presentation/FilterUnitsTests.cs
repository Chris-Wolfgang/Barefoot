using System.Globalization;
using Wolfgang.Barefoot.Web.Presentation;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Presentation;

/// <summary>
/// The digest filters in the editor's units (Barefoot#68): whole dollars and whole hours, rounded up.
/// </summary>
public sealed class FilterUnitsTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("9000", 9000)]
    [InlineData("8999.01", 9000)]
    [InlineData("1e12", int.MaxValue)]
    public void DollarsOf_when_given_an_amount_rounds_it_up_to_a_whole_dollar(string? amount, int? dollars)
    {
        decimal? value = amount is null
            ? null
            : decimal.Parse(amount, NumberStyles.Float, CultureInfo.InvariantCulture);

        Assert.Equal(dollars, FilterUnits.DollarsOf(value));
    }



    [Theory]
    [InlineData(null, null)]
    [InlineData(600, 10)]
    [InlineData(601, 11)]
    [InlineData(570, 10)]
    [InlineData(1, 1)]
    public void HoursOf_when_given_minutes_rounds_them_up_to_a_whole_hour(int? minutes, int? hours)
    {
        Assert.Equal(hours, FilterUnits.HoursOf(minutes));
    }



    [Theory]
    [InlineData(null, null)]
    [InlineData(10, 600)]
    [InlineData(-2, -120)]
    [InlineData(int.MaxValue, int.MaxValue)]
    [InlineData(int.MinValue, int.MinValue)]
    public void MinutesOf_when_given_hours_gives_their_minutes_within_an_int(int? hours, int? minutes)
    {
        Assert.Equal(minutes, FilterUnits.MinutesOf(hours));
    }
}
