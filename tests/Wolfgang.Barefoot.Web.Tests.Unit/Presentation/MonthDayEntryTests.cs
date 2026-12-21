using Wolfgang.Barefoot.Web.Presentation;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Presentation;

/// <summary>One end of a recurring window as it is entered: the days depend on the month.</summary>
public sealed class MonthDayEntryTests
{
    [Theory]
    [InlineData(null, 31)]
    [InlineData(1, 31)]
    [InlineData(2, 29)]
    [InlineData(4, 30)]
    public void Days_when_read_are_those_the_month_can_have(int? month, int expected)
    {
        var days = new MonthDayEntry(month, day: null).Days;

        Assert.Equal(1, days[0]);
        Assert.Equal(expected, days[^1]);
        Assert.Equal(expected, days.Count);
    }



    [Theory]
    [InlineData(31, 2, 29)]
    [InlineData(29, 2, 29)]
    [InlineData(15, 2, 15)]
    [InlineData(31, null, 31)]
    [InlineData(null, 4, null)]
    public void ChooseMonth_when_it_is_shorter_moves_the_day_to_its_last(int? day, int? month, int? expected)
    {
        var entry = new MonthDayEntry(month: 1, day);

        entry.ChooseMonth(month);

        Assert.Equal(month, entry.Month);
        Assert.Equal(expected, entry.Day);
    }
}
